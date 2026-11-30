param([string]$ScratchRoot = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/RepositoryChecks.ps1"
$root = (Resolve-Path "$PSScriptRoot/..").Path
function Expect-Failure([scriptblock]$test) {
    try { & $test } catch { return }
    throw 'Invalid repository state was accepted.'
}
$good = "## 0.1.0 - 2026-01-01`n`n### Added`n`n- Merges independent object edits."
Assert-ReleaseEntry 'v0.1.0' '0.1.0' $good
Expect-Failure { Assert-ReleaseEntry 'v0.1.0' '0.1.0' '## Unreleased' }
Expect-Failure { Assert-ReleaseEntry 'v0.2.0' '0.1.0' $good }
Expect-Failure { Assert-ReleaseEntry 'v0.1.0' '0.1.0' ($good.Replace('Merges', 'Fixed')) }
$manifest = Get-Content -Raw "$root/keelmatrix.website.json" | ConvertFrom-Json -AsHashtable
$meta = [pscustomobject]@{ IsPackable = 'true'; PackageId = 'KeelMatrix.JsonReconcile'; RepositoryType = 'git'
    PackageProjectUrl = 'https://github.com/KeelMatrix/JsonReconcile'; RepositoryUrl = 'https://github.com/KeelMatrix/JsonReconcile'
    PackageTags = 'keelmatrix-public-product;keelmatrix-primary' }
Assert-Classification $manifest @($meta)
foreach ($bad in 'keelmatrix-primary','keelmatrix-public-product;keelmatrix-component',
    'keelmatrix-primary;keelmatrix-public-product;keelmatrix-internal-package') {
    $meta.PackageTags = $bad
    Expect-Failure { Assert-Classification $manifest @($meta) }
}

$scratch = (Resolve-Path -LiteralPath $ScratchRoot).Path
$dir = (New-Item -ItemType Directory (Join-Path $scratch ("jr-guard-" + [guid]::NewGuid().ToString('N')))).FullName
try {
    git init --quiet $dir
    if ($LASTEXITCODE) { throw 'Cannot prepare generated-file check.' }
    Copy-Item "$root/.gitignore" "$dir/.gitignore"
    Assert-IdeIgnores $dir
    (Get-Content "$dir/.gitignore") | Where-Object { $_ -ne '*.suo' } | Set-Content "$dir/.gitignore"
    Expect-Failure { Assert-IdeIgnores $dir }
} finally {
    $resolved = (Resolve-Path -LiteralPath $dir).Path
    if ((Split-Path -Parent $resolved) -eq $scratch.TrimEnd([IO.Path]::DirectorySeparatorChar) -and
        (Split-Path -Leaf $resolved) -match '^jr-guard-[a-f0-9]{32}$') {
        Remove-Item -Recurse -Force -LiteralPath $resolved
    }
}
