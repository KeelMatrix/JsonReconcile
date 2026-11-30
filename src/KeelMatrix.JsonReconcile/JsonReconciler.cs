using System.Text.Json;
using KeelMatrix.Telemetry;

namespace KeelMatrix.JsonReconcile;

/// <summary>Reconciles three complete JSON documents using conservative three-way merge rules.</summary>
public static class JsonReconciler
{
    /// <summary>Preserves independent object edits or returns all conflicts or one rejection.</summary>
    /// <param name="baseJson">Authorized editing base, encoded as UTF-8.</param>
    /// <param name="oursJson">Proposed UTF-8 document based on the editing base.</param>
    /// <param name="theirsJson">Current UTF-8 document.</param>
    /// <param name="options">Immutable lower limits, or null for defaults.</param>
    /// <remarks>Keep input memory stable until return. Returned values require no disposal.
    /// The caller validates, authorizes and conditionally saves a merged candidate.</remarks>
    public static JsonReconcileResult Reconcile(ReadOnlyMemory<byte> baseJson, ReadOnlyMemory<byte> oursJson,
        ReadOnlyMemory<byte> theirsJson, JsonReconcileOptions? options = null) =>
        Run(baseJson, oursJson, theirsJson, options ?? JsonReconcileOptions.Default, Usage.Record);

    internal static JsonReconcileResult Run(ReadOnlyMemory<byte> baseJson, ReadOnlyMemory<byte> oursJson,
        ReadOnlyMemory<byte> theirsJson, JsonReconcileOptions limits, Action meaningfulJob)
    {
        try
        {
            var inputs = new[] { baseJson, oursJson, theirsJson };
            for (int i = 0; i < inputs.Length; i++)
                if (inputs[i].Length > limits.MaxInputBytes)
                    throw new Rejection(JsonReconcileErrorCode.InputBytes, (JsonInputRole)i);

            for (int i = 0; i < inputs.Length; i++)
                InputValidation.Scan(inputs[i], (JsonInputRole)i, limits);

            using var original = InputValidation.Parse(baseJson, JsonInputRole.Base, limits);
            using var ours = InputValidation.Parse(oursJson, JsonInputRole.Ours, limits);
            using var theirs = InputValidation.Parse(theirsJson, JsonInputRole.Theirs, limits);
            var roots = new[] { original.RootElement, ours.RootElement, theirs.RootElement };
            for (int i = 0; i < roots.Length; i++)
            {
                int remaining = limits.MaxNodes;
                InputValidation.Inspect(roots[i], (JsonInputRole)i, ref remaining);
            }

            using var merge = new MergeOperation(limits);
            var result = merge.Execute(roots[0], roots[1], roots[2], out bool changed);
            if (changed)
                meaningfulJob();
            return result;
        }
        catch (Rejection rejection)
        {
            return new JsonReconcileResult(rejection.Error);
        }
    }

    private static class Usage
    {
        private static readonly Client Client = new("jsonreconcile", typeof(JsonReconciler));

        // Shared client owns opt-out, deduplication, cadence and delivery failure isolation.
        internal static void Record()
        {
            Client.TrackActivation();
            Client.TrackHeartbeat();
        }
    }
}
