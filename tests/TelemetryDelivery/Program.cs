using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

// Each mode and case runs in its own process so neither the static product
// adapter nor a previous activation can mask a missing delivery attempt.
Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "1");
if (args is not ["opt-out" or "blocked", var scenario])
    throw new ArgumentException("Expected a delivery mode and reconciliation case.");
bool enabled = args[0] == "blocked";
bool expectDelivery = enabled && scenario != "Controls";

var builder = WebApplication.CreateEmptyBuilder(new());
builder.WebHost.UseKestrel().ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
await using var server = builder.Build();
var requests = new ConcurrentQueue<(string Metadata, string Body)>();
var retry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
server.Run(async context =>
{
    var request = context.Request;
    using var reader = new StreamReader(request.Body);
    string body = await reader.ReadToEndAsync();
    var metadata = $"{request.Method} {request.Path}{request.QueryString} {string.Join(' ', request.Headers)}";
    requests.Enqueue((metadata, body));
    context.Response.StatusCode = 503;
    await context.Response.CompleteAsync();
    if (requests.Count >= 2)
        retry.TrySetResult();
});

await server.StartAsync();
var state = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"state-{Guid.NewGuid():N}"));
try
{
    object[] first, repeated;
    using (var worker = IsolatedWorker.Start(new Uri(server.Urls.Single()), state.FullName))
    {
        Environment.SetEnvironmentVariable("DOTNET_CLI_TELEMETRY_OPTOUT", null);
        Environment.SetEnvironmentVariable("DO_NOT_TRACK", null);
        if (enabled)
            Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "0");

        first = ReconciliationCases.Run(scenario);
        // A retry of the same activation proves the shared sender saw failure
        // before another reconciliation could give it a second opportunity.
        if (expectDelivery)
        {
            try { await retry.Task.WaitAsync(TimeSpan.FromSeconds(15)); }
            catch (TimeoutException)
            {
                throw new InvalidOperationException($"Missing activation or retry for {scenario} ({requests.Count} requests).");
            }
        }
        repeated = ReconciliationCases.Run(scenario);
        if (!expectDelivery)
            await IsolatedWorker.WaitForIdlePassAsync(worker);
    }
    await server.StopAsync();

    var files = Directory.GetFiles(state.FullName, "*", SearchOption.AllDirectories);
    if (enabled && files.Length == 0)
        throw new InvalidOperationException("The isolated worker did not initialize.");
    foreach (string file in files)
    {
        if (!enabled)
            throw new InvalidOperationException("Opt-out wrote telemetry state.");
        ReconciliationCases.CheckPrivacy(Path.GetRelativePath(state.FullName, file));
        ReconciliationCases.CheckPrivacy(File.ReadAllText(file));
    }
    foreach (var request in requests)
    {
        ReconciliationCases.CheckPrivacy(request.Metadata);
        ReconciliationCases.CheckPrivacy(request.Body);
        using var body = JsonDocument.Parse(request.Body);
        var data = body.RootElement;
        if (!expectDelivery || !request.Metadata.StartsWith("POST ", StringComparison.Ordinal) ||
            data.GetProperty("tool").GetString() != "jsonreconcile" || data.GetProperty("event").GetString() != "activation" ||
            !data.GetProperty("ci").GetBoolean() || request.Body != requests.First().Body)
            throw new InvalidOperationException("Unexpected telemetry request.");
    }

    // Keep fixture data out of the build log, even when the two modes differ.
    var results = JsonSerializer.SerializeToUtf8Bytes(new { first, repeated });
    var digest = Convert.ToHexString(SHA256.HashData(results));
    Console.WriteLine(JsonSerializer.Serialize(new { Attempts = requests.Count, Digest = digest }));
}
finally
{
    Environment.SetEnvironmentVariable("KEELMATRIX_NO_TELEMETRY", "1");
    state.Delete(recursive: true);
}
