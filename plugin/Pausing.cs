using System.Windows;
using System.Windows.Input;
using NINA.Astrometry;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Equipment.Equipment.MyFilterWheel;
using NINA.Equipment.Equipment.MyFocuser;
using NINA.Equipment.Equipment.MyRotator;
using NINA.Equipment.Equipment.MyTelescope;
using NINA.Equipment.Interfaces.Mediator;
using NINA.WPF.Base.Model;

namespace NinaJs;

/// <summary>The camera, as whoever runs the script has reserved it. NINA's own pages look at the same reservation.</summary>
sealed class CameraLease(ICameraMediator camera, object owner) {
    internal Task Release() => OnUi(() => { camera.ReleaseCaptureBlock(owner); CommandManager.InvalidateRequerySuggested(); return true; });
    /// <summary>False while something else has it.</summary>
    internal Task<bool> Take() => OnUi(() => {
        if (!camera.IsFreeToCapture(owner)) return false;
        try { camera.ReleaseCaptureBlock(owner); camera.RegisterCaptureBlock(owner); } catch (Exception e) { Logger.Error(e); return false; }
        CommandManager.InvalidateRequerySuggested(); return true;
    });
    // NINA's buttons reserve it on this thread too, so nothing can come between the look and the taking
    static async Task<bool> OnUi(Func<bool> f) { var d = Application.Current?.Dispatcher; return d == null || d.CheckAccess() ? f() : await d.InvokeAsync(f); }
}

/// <summary>
/// Holds a script before its next instruction. While nothing of it runs, the camera is free for test shots.
/// The running instruction always finishes first.
/// </summary>
sealed class Pausing(ScriptMonitor monitor, Action<string> log) {
    readonly object key = new();
    TaskCompletionSource<bool>? gate; // true for Resume, false for one step
    int waiting, active; bool away;
    readonly SemaphoreSlim turn = new(1);
    HashSet<ImageHistoryPoint> before = []; Place? place;
    FilterInfo? owed; // the filter from before the pause, until it is back
    string trouble = "";

    /// <summary>Set by the panel. Inside NINA's own sequence there is none, because NINA holds the camera for that.</summary>
    internal CameraLease? Camera;
    internal Live? Live;
    /// <summary>Images taken by hand during a pause. The script does not see them.</summary>
    internal HashSet<ImageHistoryPoint> TestShots { get; } = [];

    static TaskCompletionSource<bool> Closed() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal bool IsClosed { get { lock (key) return gate != null; } }
    internal void Close() { lock (key) gate ??= Closed(); }
    internal void Open() { lock (key) { gate?.TrySetResult(true); gate = null; } }
    internal void StepOnce() { lock (key) { var g = gate; gate = Closed(); g?.TrySetResult(false); } }
    /// <summary>A new command of the prompt has reserved the camera anew.</summary>
    internal void Reset() { lock (key) away = false; Open(); }

    /// <summary>Comes back when the next instruction may run. Leave must follow when it is over.</summary>
    internal async Task Enter(Action held, CancellationToken stop) {
        var step = false;
        while (true) {
            Task<bool>? g; lock (key) { g = step ? null : gate?.Task; if (g != null) waiting++; }
            if (g != null) {
                held();
                try { await Free(); step = !await g.WaitAsync(stop); } finally { lock (key) waiting--; }
            }
            if (!await Reclaim(true, () => !step && IsClosed, stop)) {
                // A wrong filter could spoil the rest of a set, so the user decides
                step = false; Close(); monitor.Pausing(true); continue;
            }
            lock (key) if (!away && (step || gate == null)) { active++; return; }
        }
    }
    /// <summary>The cleanup runs even when paused. Only what takes pictures waits for the camera.</summary>
    internal async Task EnterCleanup(bool pictures, CancellationToken stop) {
        while (true) {
            var tries = 0; await Reclaim(pictures, () => !pictures && tries++ > 0, stop);
            lock (key) if (!away || !pictures) { active++; return; }
        }
    }
    internal async Task Leave() { lock (key) active--; await Free(); }

    bool Idle { get { lock (key) return gate != null && waiting > 0 && active == 0 && !away; } }

    async Task Free() {
        if (Camera == null || !Idle) return;
        await turn.WaitAsync();
        try {
            lock (key) { if (!Idle) return; away = true; }
            before = [.. Images()]; place = Place.Now(Live); owed = place?.Filter;
            await Camera.Release(); monitor.CameraFree(trouble); trouble = "";
        } catch (Exception e) { Logger.Error(e); } finally { turn.Release(); }
    }

    /// <summary>False if the filter could not be put back.</summary>
    async Task<bool> Reclaim(bool filter, Func<bool> giveUp, CancellationToken stop) {
        lock (key) if (Settled(filter)) return true;
        await turn.WaitAsync(stop);
        try {
            for (var told = false; ; await Task.Delay(200, stop)) {
                lock (key) { if (Settled(filter)) return true; if (!away) break; }
                if (giveUp()) return true;
                if (await Camera!.Take()) break;
                if (!told) { told = true; Logger.Info("JavaScript waits for the camera"); }
                monitor.CameraBusy();
            }
            // Others wait at the turn until this is done, so none of them starts with the wrong filter
            var good = !filter || await PutFilterBack(stop);
            lock (key) if (!away) return good;
            foreach (var i in Images()) if (!before.Contains(i)) lock (TestShots) TestShots.Add(i);
            if (place != null && Place.Now(Live)?.Since(place) is { Length: > 0 } changes) log($"Changed during the pause: {changes}.{(good ? " The script goes on from there." : "")}");
            lock (key) away = false;
            return good;
        } finally { turn.Release(); }
    }
    bool Settled(bool filter) => !away && !(filter && owed != null);

    async Task<bool> PutFilterBack(CancellationToken stop) {
        if (owed is not { } f) return true;
        string? why = null;
        try {
            var now = Live?.Devices.GetValueOrDefault("filterWheel")?.Invoke() as FilterWheelInfo;
            if (now is not { Connected: true }) why = "The filter wheel is not connected";
            // While it moves, NINA still shows the filter from before
            else if (now.IsMoving || now.SelectedFilter?.Position != f.Position) {
                monitor.FilterBack(f.Name);
                var got = await Task.Run(() => Live!.ChangeFilter(f, stop), stop);
                if (got?.Position == f.Position) log($"The filter is back to {f.Name}."); else why = "The filter wheel did not get there";
            }
        } catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; } catch (Exception e) { Logger.Error(e); why = e.Message; }
        owed = null;
        if (why == null) return true;
        trouble = $"The filter could not be put back to {f.Name}. Resume goes on with the filter that is in place.";
        log($"The filter could not be put back to {f.Name}: {why.TrimEnd('.')}."); return false;
    }

    List<ImageHistoryPoint> Images() { try { return Live?.All() ?? []; } catch (Exception e) { Logger.Error(e); return []; } }

    /// <summary>What a user may well change during a pause, and a script would not notice.</summary>
    sealed record Place(FilterInfo? Filter, int? Focuser, double? Rotator, Coordinates? Mount, bool? Tracking, bool? Parked) {
        internal static Place? Now(Live? live) {
            if (live == null) return null;
            T? Get<T>(string name) where T : NINA.Equipment.Equipment.DeviceInfo { try { return live.Devices.GetValueOrDefault(name)?.Invoke() is T { Connected: true } i ? i : null; } catch (Exception e) { Logger.Error(e); return null; } }
            var mount = Get<TelescopeInfo>("mount");
            return new(Get<FilterWheelInfo>("filterWheel")?.SelectedFilter, Get<FocuserInfo>("focuser")?.Position, Get<RotatorInfo>("rotator")?.MechanicalPosition, mount?.Coordinates?.Transform(Epoch.J2000), mount?.TrackingEnabled, mount?.AtPark);
        }
        internal string Since(Place o) {
            var all = new List<string>();
            if (Filter != null && o.Filter != null && Filter.Position != o.Filter.Position) all.Add($"filter {o.Filter.Name} to {Filter.Name}");
            if (Focuser is { } f && o.Focuser is { } g && f != g) all.Add($"focuser {g} to {f}");
            if (Rotator is { } r && o.Rotator is { } q && Math.Abs(Math.IEEERemainder(r - q, 360)) >= 0.5) all.Add($"rotator by {Math.Abs(Math.IEEERemainder(r - q, 360)):0.#}°");
            if (Parked is { } p && o.Parked is { } was && p != was) all.Add(p ? "mount parked" : "mount unparked");
            // Guiding and the wobble of a mount stay below an arcminute
            if (Mount != null && o.Mount != null && Apart(Mount, o.Mount) is var d && d >= 1 / 60.0) all.Add($"mount moved by {(d < 1 ? $"{d * 60:0}'" : $"{d:0.#}°")}");
            if (Tracking is { } t && o.Tracking is { } had && t != had) all.Add(t ? "tracking on" : "tracking off");
            return string.Join(", ", all);
        }
        static double Apart(Coordinates a, Coordinates b) {
            double R(double d) => d * Math.PI / 180; var h = Math.Pow(Math.Sin(R(a.Dec - b.Dec) / 2), 2) + Math.Cos(R(a.Dec)) * Math.Cos(R(b.Dec)) * Math.Pow(Math.Sin(R(a.RADegrees - b.RADegrees) / 2), 2);
            return 2 * Math.Asin(Math.Min(1, Math.Sqrt(h))) * 180 / Math.PI;
        }
    }
}
