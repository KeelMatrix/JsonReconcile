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

```bash
dotnet add package KeelMatrix.JsonReconcile --version 0.1.0
```
'@
$notice = @'
> [!IMPORTANT]
> This project is currently under active development and has not yet
> been released. The NuGet package is not available at this time.
> Installation instructions are provided in anticipation of the first
> public release.
'@
$badge = '![Status: Unreleased](https://img.shields.io/badge/Status-Unreleased-yellow)'
$stale = @(
    "$badge`n`n$final"
    foreach ($words in 'not available', '**not available**', '[not *available*](https://example.org)',
        "not`n> available", "not  `n> available", "not\`n> available", 'not<br>available',
        'not<br/>available', 'not<BR />available', "not<br />`n> available") {
        $notice.Replace('not available', $words) + "`n`n$final"
    }
    $notice.Replace('This project', '<p>This project').Replace('public release.', 'public release.</p>') + "`n`n$final"
    foreach ($heading in '## Installation (Coming Soon)', '## Installation (**Coming Soon**)',
        '## [Installation (Coming Soon)](https://example.org)', '## Installation (Coming<br/>Soon)',
        '<h2>Installation (Coming Soon)</h2>', '<h2>Installation (<em>Coming</em><br>Soon)</h2>') {
        $final.Replace('## Install', $heading)
        "$final`n`n$heading"
        "$heading`n`n$final"
    }
)

# Close the updated ZIP before reading its README the way the package inspector does.
function Test-ReadmePair([string]$rootText, [string]$packedText, [string]$expectedError) {
    $memory = [IO.MemoryStream]::new()
    try {
        $file = [IO.File]::OpenRead($PackagePath)
        try { $file.CopyTo($memory) } finally { $file.Dispose() }
        $memory.Position = 0
        $archive = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Update, $true)
        try {
            $stream = $archive.GetEntry('README.md').Open()
            try {
                $stream.SetLength(0)
                $stream.Write([Text.Encoding]::UTF8.GetBytes($packedText))
            } finally { $stream.Dispose() }
        } finally { $archive.Dispose() }
        $memory.Position = 0
        $archive = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read)
        try {
            $entry = $archive.GetEntry('README.md')
            if ($expectedError) {
                Expect-ReadmeFailure { Assert-ReleaseReadmes $rootText $entry } $expectedError
            } else {
                Assert-ReleaseReadmes $rootText $entry
            }
        } finally { $archive.Dispose() }
    } finally { $memory.Dispose() }
}

Test-ReadmePair $final $final
foreach ($text in $stale) {
    Test-ReadmePair $text $final 'Unreleased marker in root README.'
    Test-ReadmePair $final $text 'Unreleased marker in packed README.'
}
Test-ReadmePair ($final.Replace('## Install', '## Setup')) $final 'Expected an Install heading in root README.'
Test-ReadmePair ($final.Replace('## Install', '## [**Install**](https://example.org)')) $final
$examples = @'
<p>Installation (Coming Soon)</p>
<p>The NuGet package is not</p><p>available at this time.</p>

~~~html
<h2>Installation (Coming Soon)</h2>
<p>The NuGet package is not available at this time.</p>
~~~
'@
$htmlInstall = $final.Replace('## Install', '<h2><em>Install</em></h2>')
Test-ReadmePair "$htmlInstall`n`n$examples" "$final`n`n$examples"
