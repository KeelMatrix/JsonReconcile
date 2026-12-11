param([Parameter(Mandatory)][string]$PackagePath)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/RepositoryChecks.ps1"

function Expect-ReadmeFailure([scriptblock]$check, [string]$message) {
    try { & $check } catch {
        if ($_.Exception.Message -ne $message) { throw }
        return
    }
    throw "Expected validation to fail: $message"
}

$final = @'
# Example

> [!IMPORTANT]
> Validate the result before saving.

## Install

Use the package manager.
'@
$notice = @'
> [!IMPORTANT]
> This project is currently under active development and has not yet
> been released. The NuGet package is not available at this time.
> Installation instructions are provided in anticipation of the first
> public release.
'@
$markers = @(
    '![Status: Unreleased](https://img.shields.io/badge/Status-Unreleased-yellow)'
    $notice
    '## Installation (Coming Soon)'
)

# Change only the README in an in-memory copy of the package produced by pack.
$memory = [IO.MemoryStream]::new()
try {
    $file = [IO.File]::OpenRead($PackagePath)
    try { $file.CopyTo($memory) } finally { $file.Dispose() }
    $memory.Position = 0
    $archive = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $archive.GetEntry('README.md')
        foreach ($packedMarker in @('') + $markers) {
            $stream = $entry.Open()
            try {
                $stream.SetLength(0)
                $stream.Write([Text.Encoding]::UTF8.GetBytes("$final`n`n$packedMarker"))
            } finally { $stream.Dispose() }
            if ($packedMarker) {
                Expect-ReadmeFailure { Assert-ReleaseReadmes $final $entry } 'Unreleased marker in packed README.'
                continue
            }
            Assert-ReleaseReadmes $final $entry
            foreach ($rootMarker in $markers) {
                Expect-ReadmeFailure { Assert-ReleaseReadmes "$final`n`n$rootMarker" $entry } 'Unreleased marker in root README.'
            }
            Expect-ReadmeFailure { Assert-ReleaseReadmes ($final.Replace('## Install', '## Setup')) $entry } 'Expected an Install heading in root README.'
        }
    } finally { $archive.Dispose() }
} finally { $memory.Dispose() }
