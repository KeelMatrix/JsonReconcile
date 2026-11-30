# Repository Guide

The library and its API ledger live in `src/KeelMatrix.JsonReconcile`. Read the applicable section of `docs/reconciliation.md` before changing observable behavior. Search for callers and relevant cases in `tests` and the built-package examples in `samples`.

Keep changes focused. Run the affected tests while editing, then run the repository validation described in [CONTRIBUTING.md](CONTRIBUTING.md). Include changed behavior, affected frameworks and package-consumer results in the pull request.
