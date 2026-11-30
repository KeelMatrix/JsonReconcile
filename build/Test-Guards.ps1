param([string]$ScratchRoot = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/RepositoryChecks.ps1"
$root = (Resolve-Path "$PSScriptRoot/..").Path
function Expect-Failure([scriptblock]$test) {
    try { & $test } catch { return }
    throw 'Invalid repository state was accepted.'
}
$open = "## [Unreleased]`n`n### Changed`n`n- Planned work.`n`n"
$title = '## [1.2.3] - 2025-01-31'
$added = "### Added`n`n- Merges independent object edits."
$good = "$open$title`n`n$added"
Assert-ReleaseEntry 'v1.2.3' '1.2.3' $good
Assert-ReleaseEntry 'v1.2.3' '1.2.3' ($good.Replace($title, "$title`n`nRelease status: Final.").Replace("`n","`r`n"))
Expect-Failure { Assert-ReleaseEntry 'v1.2.4' '1.2.3' $good }
foreach ($invalid in $open, $good.Replace('1.2.3','1.2.4'), $good.Replace('1.2.3]','1.2.3'),
    $good.Replace('2025-01-31','2025-02-30'), $good.Replace('2025-01-31','2999-01-01'),
    "$good`n$title`n$added", "$good`n## 1.2.3 - Planned", "$good`n### Added`n- More.",
    "$good`n### Fixed`n- Another entry.", "$title`n- Outside Added.`n### Added",
    "$title`n### Added`n$open", "~~~markdown`n$good`n~~~", "$title`n### Added`n~~~text`n- Example only.`n~~~",
    "<!--`n$good`n-->", $good.Replace('Merges','Previously merged')) {
    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' $invalid }
}
foreach ($status in 'Draft','TBD','Pending','Planned','Unreleased','Unpublished','Not yet published','Not released','Undecided') {
    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' ($good.Replace($title, "$title`nRelease status: $status.")) }
}
$manifest = Get-Content -Raw "$root/keelmatrix.website.json"
$meta = [pscustomobject]@{ IsPackable = 'true'; PackageId = 'KeelMatrix.JsonReconcile'; RepositoryType = 'git'
    PackageProjectUrl = 'https://github.com/KeelMatrix/JsonReconcile'; RepositoryUrl = 'https://github.com/KeelMatrix/JsonReconcile'
    PackageTags = 'keelmatrix-public-product;keelmatrix-primary' }
Assert-Classification $manifest @($meta)
foreach ($field in 'schemaVersion','visibility','role') {
    $data = $manifest | ConvertFrom-Json -AsHashtable
    $owner = if ($field -eq 'schemaVersion') { $data } else { $data.packages[$meta.PackageId] }
    $valid = $owner[$field]
    $owner.Remove($field)
    Expect-Failure { Assert-Classification (ConvertTo-Json $data -Depth 8) @($meta) }
    $wrongType = if ($field -eq 'schemaVersion') { '1' } else { 1 }
    foreach ($invalid in $null, $true, $wrongType, @(), @($valid), @($valid,$valid), @{}, 'unknown', 2) {
        $owner[$field] = $invalid
        Expect-Failure { Assert-Classification (ConvertTo-Json $data -Depth 8) @($meta) }
    }
}
Expect-Failure { Assert-Classification "[$manifest]" @($meta) }
Expect-Failure { Assert-Classification ($manifest.Replace($meta.PackageId,'Other.Package')) @($meta) }
foreach ($bad in 'keelmatrix-primary','keelmatrix-public-product;keelmatrix-component',
    'keelmatrix-primary;keelmatrix-public-product;keelmatrix-internal-package',
    'keelmatrix-primary;keelmatrix-public-product;keelmatrix-component',
    'keelmatrix-primary;keelmatrix-primary;keelmatrix-public-product','keelmatrix-primary;KeelMatrix-Public-Product') {
    $meta.PackageTags = $bad
    Expect-Failure { Assert-Classification $manifest @($meta) }
}

$scratch = (Resolve-Path -LiteralPath $ScratchRoot).Path
$dir = (New-Item -ItemType Directory (Join-Path $scratch ("jr-guard-" + [guid]::NewGuid().ToString('N')))).FullName
try {
    git init --quiet $dir
    if ($LASTEXITCODE) { throw 'Cannot prepare generated-file check.' }
    Copy-Item "$root/.gitignore" "$dir/.gitignore"
    Assert-RepositoryIgnores $dir
    (Get-Content "$dir/.gitignore") | Where-Object { $_ -ne '*.suo' } | Set-Content "$dir/.gitignore"
    Expect-Failure { Assert-RepositoryIgnores $dir }
} finally {
    $resolved = (Resolve-Path -LiteralPath $dir).Path
    if ((Split-Path -Parent $resolved) -eq $scratch.TrimEnd([IO.Path]::DirectorySeparatorChar) -and
        (Split-Path -Leaf $resolved) -match '^jr-guard-[a-f0-9]{32}$') {
        Remove-Item -Recurse -Force -LiteralPath $resolved
    }
}
