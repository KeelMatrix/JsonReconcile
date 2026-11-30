# Security Policy

## Reporting a Vulnerability

Report security issues privately to **keelmatrix@gmail.com** or through a private GitHub security advisory. Keep vulnerability details out of public issues. Include the package version, runtime, synthetic input, observed impact and steps to reproduce. Use public issues for ordinary bugs with sanitized examples.

## Supported Versions

Security fixes prioritize the latest released line. Reports are handled on a best-effort basis.

## Application Boundaries

Authorize the editing base and proposed fields, validate the combined state and save conditionally with a fresh concurrency token. Host policy controls who may see conflict paths and snapshots. Set request budgets appropriate to your endpoint. The synchronous engine accepts bounded whole documents and returns atomic results. [Reconciliation contract](docs/reconciliation.md) · [Privacy](PRIVACY.md)
