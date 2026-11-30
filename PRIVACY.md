# Privacy

JsonReconcile processes document content in memory. The engine does not log JSON, property names, pointers, IDs, hashes or parser messages. Conflict results contain document values for the caller. The host controls their display and storage. Managed memory follows normal garbage collection.

A valid job with a semantic edit and a merge or actionable conflict gives KeelMatrix.Telemetry an activation and heartbeat opportunity for `jsonreconcile`. Rejections and formatting-only, reordered or numerically equivalent no-ops produce no opportunity. The product adds no event fields. Shared delivery is best effort and isolated from reconciliation. It can use local state and the network.

Set `KEELMATRIX_NO_TELEMETRY=1` before process startup to disable telemetry. Development, tests and CI use this setting. The shared package maintains its event fields, opt-out precedence, storage, delivery and retention details. [Telemetry privacy policy](https://github.com/KeelMatrix/Telemetry/blob/main/PRIVACY.md)
