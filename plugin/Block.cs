using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;

namespace NinaJs;

/// <summary>
/// A real NINA instruction set behind each nina.target, loopWhile, parallel branch and cleanup of a script, so that triggers,
/// conditions and other plugins find what they expect. It is attached to its parent but never listed there.
/// </summary>
sealed class Block : SequentialContainer {
    /// <summary>A condition's watchdog, or an instruction set to skip its set on errors, ends a set this way.</summary>
    public Action Interrupted = () => { };
    public override Task Interrupt() { Interrupted(); return Task.CompletedTask; }
    public override string ToString() => "JavaScript block";
}

/// <summary>What a script's block has going on. The script itself is the outermost one.</summary>
sealed class Scope {
    public required int Id; public Scope? Parent; public required ISequenceContainer Container;
    /// <summary>The token is kept apart, because it can still be asked after its source is gone.</summary>
    public required CancellationTokenSource Cts { get => cts; set { cts = value; Token = value.Token; } }
    CancellationTokenSource cts = null!; public CancellationToken Token { get; private set; }
    /// <summary>The set around this block that carries its target, if it has one.</summary>
    public ISequenceContainer? Target;
    public readonly List<ISequenceTrigger> Triggers = new(); public List<ISequenceCondition> Conditions = new();
    public ISequenceItem? Previous; public Task? Step; public int Passes;
    public readonly List<Scope> Open = new(); public bool Parallel;
    /// <summary>A condition or an instruction ended this block early. The script leaves it without an error.</summary>
    public volatile bool Ended;
    /// <summary>Runs after the script or its block ended, also after Stop. No triggers, conditions or pauses in here.</summary>
    public bool Cleanup;
    /// <summary>The time limits of the functions given to nina.atEnd, in the order they were given.</summary>
    public readonly List<double> AtEnd = new();
    /// <summary>A function given to a trigger. Other triggers and the conditions around it wait until it is done.</summary>
    public bool Quiet;
    public Task? Closing;
}
