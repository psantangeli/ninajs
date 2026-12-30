using System.IO;
using Newtonsoft.Json;
using NINA.Core.Enum;
using NINA.Core.Model;
using NINA.Sequencer;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;

namespace NinaJs;

/// <summary>Stands where NINA's sequencer page has instructions that the user puts into a trigger or an instruction. Runs a function of the script.</summary>
sealed class FunctionItem(Func<FunctionItem, CancellationToken, Task> run) : SequenceItem {
    public override object Clone() => new FunctionItem(run) { Name = Name };
    public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) => run(this, token);
    public override string ToString() => "JavaScript function";
}

/// <summary>Decides when to act like another trigger, but runs a function of the script instead of what that one does.</summary>
class FunctionTrigger : SequenceTrigger {
    public ISequenceTrigger When { get; } readonly FunctionItem function; bool active;
    FunctionTrigger(ISequenceTrigger when, FunctionItem function) { When = when; this.function = function; Name = when.Name; Category = when.Category; Icon = when.Icon; Description = when.Description; }
    public static ISequenceTrigger Make(ISequenceTrigger when, FunctionItem f) => when is IMeridianFlipTrigger m ? new Flip(m, f) : new FunctionTrigger(when, f);

    /// <summary>Other triggers look for a flip that is near, so this one must still be found.</summary>
    sealed class Flip(IMeridianFlipTrigger m, FunctionItem f) : FunctionTrigger(m, f), IMeridianFlipTrigger { public DateTime LatestFlipTime => m.LatestFlipTime; public DateTime EarliestFlipTime => m.EarliestFlipTime; }

    public override bool ShouldTrigger(ISequenceItem previous, ISequenceItem next) => When.ShouldTrigger(previous, next);
    public override bool ShouldTriggerAfter(ISequenceItem previous, ISequenceItem next) => When.ShouldTriggerAfter(previous, next);
    public override async Task Execute(ISequenceContainer context, IProgress<ApplicationStatus> progress, CancellationToken token) {
        function.ResetProgress(); function.AttachNewParent(context);
        try {
            await function.Run(progress, token);
            if (function.Status == SequenceEntityStatus.FAILED) throw new SequenceEntityFailedException("its function failed");
        } finally {
            function.AttachNewParent(null);
            // As Powerups' DIY trigger does, for triggers that remember having fired
            if (active) { When.SequenceBlockTeardown(); When.SequenceBlockInitialize(); }
        }
    }
    public override void AfterParentChanged() => When?.AttachNewParent(Parent);
    public override void Initialize() => When.Initialize();
    public override void SequenceBlockInitialize() { active = true; When.SequenceBlockInitialize(); }
    public override void SequenceBlockStarted() => When.SequenceBlockStarted();
    public override void SequenceBlockFinished() => When.SequenceBlockFinished();
    public override void SequenceBlockTeardown() { active = false; When.SequenceBlockTeardown(); }
    public override void Teardown() => When.Teardown();
    public override object Clone() => throw new NotSupportedException();
    public override string ToString() => When.ToString()!;
}

public partial class Catalog {
    // Triggers whose only purpose is to hold another trigger and instructions for it
    static bool HoldsTrigger(object o) => o is ISequenceTrigger && o.GetType().Name is "DIYTrigger" or "ConditionalTrigger" or "DiytriggerTrigger";

    /// <summary>The sets inside an element that the user fills on NINA's sequencer page, by name.</summary>
    internal static List<System.Reflection.PropertyInfo> Sets(object o) => o is IImmutableContainer || HoldsTrigger(o) ? [] : o.GetType().GetProperties().Where(p =>
        p.Name is not ("Parent" or "TriggerRunner") && p.GetIndexParameters().Length == 0 && typeof(ISequenceContainer).IsAssignableFrom(p.PropertyType) && p.IsDefined(typeof(JsonPropertyAttribute), true)).GroupBy(p => p.Name).Select(g => g.First()).ToList();

    /// <summary>Whether a function may follow the settings, and what it is for.</summary>
    internal static string? TakesFunction(object o) =>
        o is ISequenceTrigger ? HoldsTrigger(o) ? null : Main(o) != null || Filled(o) != null ? "The function has the instructions of this trigger." : "With a function, that runs in place of what the trigger does."
        : Main(o) != null || Fillable(o) ? "The function has the instructions inside." : null;
    static bool Fillable(object o) => o is ISequenceContainer and not (IImmutableContainer or ScriptContainer or ISequenceRootContainer);
    static System.Reflection.PropertyInfo? Main(object o) => Sets(o) is { Count: 1 } one ? one[0] : Sets(o).FirstOrDefault(p => p.Name == "Instructions");
    /// <summary>Plugins such as Powerups' own meridian flip let the user change the instructions that NINA's triggers keep to themselves.</summary>
    static ISequenceContainer? Filled(object o) => o is SequenceTrigger { TriggerRunner: { Items.Count: > 0 } r } && Plugin(o) != "NINA.Sequencer" && r.GetType() != typeof(SequentialContainer) ? r : null;

    ISequenceEntity Fill(ISequenceEntity e, IReadOnlyDictionary<string, FunctionItem>? functions) {
        if (functions == null || functions.Count == 0) return e;
        var name = e.GetType().Name;
        if (HoldsTrigger(e)) throw new ArgumentException($"{name} is not needed here. Give the function to the trigger that should start it, such as nina.triggers.DitherAfterExposures({{ AfterExposures: 5 }}, async () => {{ ... }})");
        foreach (var (set, f) in functions) {
            if (set != "") {
                var p = Sets(e).FirstOrDefault(p => p.Name == set) ?? throw new ArgumentException($"{name} has no instructions called {set}. " + (Sets(e) is { Count: > 0 } all ? "It has: " + string.Join(", ", all.Select(x => x.Name)) : "It takes no function there"));
                Put(p.GetValue(e) as ISequenceContainer, f);
            }
            else if (Main(e) is { } main) Put(main.GetValue(e) as ISequenceContainer, f);
            else if (Filled(e) is { } own) Put(own, f);
            else if (e is ISequenceTrigger t) return FunctionTrigger.Make(t, f);
            else if (Fillable(e)) Put((ISequenceContainer)e, f);
            else throw new ArgumentException($"{name} takes no function");
        }
        return e;
        void Put(ISequenceContainer? into, FunctionItem f) {
            if (into == null) throw new ArgumentException($"{name} has no place for a function");
            foreach (var i in into.GetItemsSnapshot()) into.Remove(i);
            into.Add(f);
        }
    }
}
