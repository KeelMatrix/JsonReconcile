# Changelog

This changelog records user-visible changes to KeelMatrix.JsonReconcile.

## [Unreleased]

## [0.1.0] - 2026-12-13

### Added

- Merges independent edits to object members by comparing the original UTF-8 JSON document with the proposed and current versions.
- Compares numbers by exact decimal value within the supported range and treats arrays and strings as whole values.
- Reports each conflict with a JSON Pointer and owned snapshots of the base, proposed and current states, distinguishing a missing member from JSON null.
- Returns a rejection code and no partial result when an input is invalid or a [configured limit](docs/reconciliation.md#limits-and-failures) is exceeded.
