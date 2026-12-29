// Test only: gives one test copy of NINA a data folder of its own, so it can run beside the user's NINA and never touches its profiles or plugins.
using System.Reflection;
class StartupHook {
    public static void Initialize() {
        if (Environment.GetEnvironmentVariable("NINAJS_TEST_DATA") is not { Length: > 0 } dir) return;
        Assembly.Load("NINA.Core").GetType("NINA.Core.Utility.CoreUtil", true)!.GetField("APPLICATIONTEMPPATH")!.SetValue(null, dir);
    }
}
