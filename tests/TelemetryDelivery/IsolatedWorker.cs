using System.Net;
using System.Reflection;
using KeelMatrix.JsonReconcile;
using KeelMatrix.Telemetry;

// Telemetry 0.1.1 has a loopback hook but no public state-directory override.
// Prepare the same worker the adapter will obtain, while process opt-out is still
// active. Do not send any requests here. Only Reconcile may trigger delivery.
internal static class IsolatedWorker
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static IDisposable Start(Uri endpoint, string directory)
    {
        if (!endpoint.IsLoopback || Environment.GetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY") != "1")
            throw new InvalidOperationException("Expected loopback and process opt-out before setup.");

        HttpClient.DefaultProxy = new WebProxy(endpoint);
        Environment.SetEnvironmentVariable("CI", "true");
        Environment.SetEnvironmentVariable("GITHUB_SERVER_URL", "https://example.invalid");
        Environment.SetEnvironmentVariable("GITHUB_REPOSITORY", "fixtures/synthetic");

        var assembly = typeof(Client).Assembly;
        var config = assembly.GetType("KeelMatrix.Telemetry.TelemetryConfig", throwOnError: true)!;
        config.GetMethod("SetUrlOverrideForTests", Static)!.Invoke(null, [endpoint]);
        var registry = assembly.GetType("KeelMatrix.Telemetry.Infrastructure.TelemetryWorkerRegistry", throwOnError: true)!;
        var worker = (IDisposable)registry.GetMethod("GetOrCreate", Static)!.Invoke(null, ["jsonreconcile", typeof(JsonReconciler)])!;
        try
        {
            var context = worker.GetType().GetField("runtimeContext", Instance)!.GetValue(worker)!;
            var type = context.GetType();
            type.GetField("rootDirectory", Instance)!.SetValue(context, directory);
            if ((Uri)type.GetProperty("Url", Instance)!.GetValue(context)! != endpoint ||
                (string)type.GetMethod("GetRootDirectory", Instance)!.Invoke(context, null)! != directory)
                throw new InvalidOperationException("Could not isolate the telemetry worker.");
            return worker;
        }
        catch
        {
            worker.Dispose();
            throw;
        }
    }

    // Observe a full pass starting after the calls, even if a cycle was already
    // running. An empty capture after an arbitrary delay would be inconclusive.
    internal static async Task WaitForIdlePassAsync(IDisposable worker)
    {
        var type = worker.GetType();
        for (int i = 0; i < 2; i++)
        {
            var cycle = type.GetProperty("CompletedTestCycle", Instance)!.GetValue(worker);
            var completed = (Task)type.GetMethod("WaitForTestCycleAsync", Instance)!.Invoke(worker, [cycle])!;
            await completed.WaitAsync(TimeSpan.FromSeconds(15));
        }
    }
}
