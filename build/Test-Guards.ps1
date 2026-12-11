param([string]$ScratchRoot = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/RepositoryChecks.ps1"
$root = (Resolve-Path "$PSScriptRoot/..").Path
function Expect-Failure([scriptblock]$test, [string]$message = 'Invalid repository state was accepted.') {
    try { & $test } catch { return }
    throw $message
}
$open = "## [Unreleased]`n`n### Changed`n`n- Planned work.`n`n"
$title = '## [1.2.3] - 2025-01-31'
$added = "### Added`n`n- Merges independent object edits."
$good = "$open$title`n`n$added"
Assert-ReleaseEntry 'v1.2.3' '1.2.3' $good
Expect-Failure { Assert-ReleaseEntry 'v1.2.4' '1.2.3' $good }
foreach ($invalid in $open, $good.Replace('1.2.3','1.2.4'), $good.Replace('1.2.3]','1.2.3'),
    $good.Replace('2025-01-31','2025-02-30'), $good.Replace('2025-01-31','2999-01-01'),
    "$good`n$title`n$added", "$good`n## 1.2.3 - Planned", "$good`n### Added`n- More.",
    "$good`n### Fixed`n- Another entry.", "$title`n- Outside Added.`n### Added",
    "$title`n### Added`n$open", "~~~markdown`n$good`n~~~", "$title`n### Added`n~~~text`n- Example only.`n~~~",
    "<!--`n$good`n-->") {
    foreach ($ending in "`n", "`r`n") {
        Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' ($invalid.Replace("`n", $ending)) }
    }
}
foreach ($status in 'Draft','TBD','Pending','Planned','Unreleased','Unpublished','Not yet published','Not released','Undecided') {
    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' ($good.Replace($title, "$title`nRelease status: $status.")) }
}

# Put each spelling in both a paragraph and a list item beside a real capability.
$formats = @('Release status: {0}.', '**Release status:** {0}.', 'Release status: **{0}**.',
    '*Release status*: __{0}__.', '__Release status: {0}.__', '{0}', '**{0}**', '_{0}_.')
foreach ($ending in "`n", "`r`n") {
    foreach ($format in $formats) {
        foreach ($state in 'Final','Draft','Pending') {
            $marker = $format -f $state
            foreach ($entry in "$open$title`n`n$marker`n`n$added", "$good`n- $marker") {
                $inputText = $entry.Replace("`n", $ending)
                if ($state -eq 'Final') {
                    Assert-ReleaseEntry 'v1.2.3' '1.2.3' $inputText
                } else {
                    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' $inputText } "Accepted provisional entry: $inputText"
                }
            }
        }
    }
}
foreach ($marker in 'Finalized','Released','Published') {
    Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- **Release status:** _${marker}_."
}
foreach ($marker in '**Release status:**', '**Release status:** _Uncertain_.', '**TBD**.', '_Not yet published_.',
    '**Pending publication**.', 'Draft release.', 'Release status: **Draft**.') {
    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- $marker" }
}
Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$title`n### Added`n- **Release status:** Final." }
Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$title`n### Added`n- <h4>Capabilities</h4>" }
Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good  `n**Pending**" }
Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- **Release`n  status:** [Draft](https://example.org)." }
Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- Reports edits that are`n  pending.`n- **Release`n  status:** [Final](https://example.org)."
Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- Draft release notes can contain unpublished edits.`n- Reports previously pending decisions."
Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n`n~~~text`nRelease status: Draft.`n~~~`n`n## [1.2.2] - 2025-01-01`n`n**Pending**"

# Check visible prose in the dated entry, including text outside its capability list.
$history = @(
    'Now preserves independent edits.',
    'The reconciler now preserves independent edits.',
    'Independent edits now survive instead of overwriting each other.',
    'No longer drops edits to sibling properties.',
    'Edits are no longer lost during reconciliation.',
    'Previously, the library dropped independent edits.',
    'The reconciler previously dropped independent edits.',
    'The JSON reconciler previously lost independent JSON edits.',
    'The comparison previously dropped independent edits.',
    'The JSON reconciler previously lost edits in an unpublished build.',
    'Previously, the JSON reconciler lost independent JSON edits.',
    'The reconciler (previously, the reconciler dropped independent edits) preserves independent edits.',
    'Preserves edits (the JSON reconciler formerly lost them).',
    'Preserves edits (previously, independent edits were lost).',
    'Formerly discarded values are now preserved.',
    'The library formerly returned the wrong pointer.',
    'The engine previously emitted text but now returns structured conflicts.',
    'Used to discard edits to sibling properties.',
    'Independent edits used to disappear.',
    'Reconciliation used to overwrite sibling edits.',
    'Fixed a bug in an unpublished build that lost independent JSON edits.',
    'Fixes lost edits in nested objects.',
    'Corrected numeric comparisons for large values.',
    'Resolved an issue with missing properties.',
    'Addressed incorrect comparisons for decimals.',
    'This removes a regression in conflict detection.',
    'This fixes an off-by-one error in the input limit.',
    'Changed from silently dropping edits to reporting conflicts.',
    'The default changed from merging arrays to replacing them.',
    'This removes the previous workaround for stale edits.',
    'A bug in conflict reporting was fixed.',
    'Reports a conflict. **Previously**, independent edits were discarded.',
    "The reconciler **no`n  longer** drops edits."
)
$capabilities = @(
    'Accepts a JSON property named `now`.',
    'Accepts pointers no longer than the configured limit.',
    'Identifies properties that no longer exist in the current document.',
    'Compares a previously saved base with current edits.',
    'Previously saved documents can supply the common base.',
    'Reads formerly active records.',
    'Reports the pointer used to locate each conflict.',
    'The pointer used to locate each conflict is included in the result.',
    'The pointer used to locate each conflict is relative to the document root.',
    'The pointer (used to locate each conflict) is included in the result.',
    'Reports the version used to interpret the input.',
    'Uses fixed limits and fixed-size buffers.',
    'Fixed limits apply to every input.',
    'Accepts proposed fixes for conflicting edits.',
    'Validates corrected values before saving.',
    'Reports whether a conflict was resolved by the caller.',
    'Resolved conflicts can be inspected by the caller.',
    'Returns the value addressed by a JSON pointer.',
    'Removing a property is an edit. This removes the key from the resulting object.',
    'The configured budget is immutable. This fixes the upper bound at construction.',
    'Checks whether a value changed from null to missing.',
    'The value changed from null to missing is reported as a deletion.',
    'Reports the value (changed from null to missing) as a deletion.'
)
# Each break continues the same paragraph. A status marker occupies a visible line.
$splitHistory = @(
    'The reconciler no|longer drops edits.',
    'Reconciliation used|to overwrite sibling edits.',
    'The default changed|from merging arrays to replacing them.',
    'This|removes a regression in conflict detection.',
    'This|fixes the previous workaround for stale edits.'
)
foreach ($ending in "`n", "`r`n") {
    $dated = $good.Replace("`n", $ending)
    foreach ($prefix in '', '- ') {
        $indent = ' ' * $prefix.Length
        foreach ($join in ' ', "$ending$indent", "  $ending$indent", "\$ending$indent", '<br/>') {
            foreach ($sentence in $splitHistory) {
                $entry = "$dated$ending$ending$prefix" + $sentence.Replace('|', $join)
                Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' $entry } "Accepted repair history: $entry"
            }
        }
        foreach ($hardBreak in "  $ending$indent", "\$ending$indent", '<br>', '<BR />') {
            foreach ($status in '**Pending**', 'Release status: Draft.') {
                $entry = "$dated$ending$ending${prefix}Reports edits.$hardBreak$status${hardBreak}Returns a pointer."
                Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' $entry } "Accepted provisional status: $entry"
            }
            $entry = "$dated$ending$ending${prefix}Reports edits.${hardBreak}Release status: Final.${hardBreak}Returns a pointer."
            Assert-ReleaseEntry 'v1.2.3' '1.2.3' $entry
        }
    }
    # Unrelated paragraphs and sibling list items have independent subjects.
    Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$dated$ending${ending}The default changed$ending${ending}from null to missing."
    Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$dated$ending- The default changed$ending- from null to missing."
    foreach ($sentence in $history) {
        foreach ($entry in "$good`n- $sentence", "$title`n`n$sentence`n`n$added") {
            $inputText = $entry.Replace("`n", $ending)
            Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' $inputText } "Accepted repair history: $sentence"
        }
    }
    $legitimate = $good + "`n- " + ($capabilities -join "`n- ")
    $outsideHistory = 'Fixed a bug in an unpublished build.'
    $outside = $legitimate.Replace('Planned work.', $outsideHistory) + "`n`n## [1.2.2] - 2025-01-01`n`n### Fixed`n`n- $outsideHistory"
    Assert-ReleaseEntry 'v1.2.3' '1.2.3' ($outside.Replace("`n", $ending))
}

foreach ($paragraph in '<p>The reconciler no<br/>longer drops edits.</p>',
    '<p>Merges edits.</p><p>Release status: Draft.</p>') {
    Expect-Failure { Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n`n$paragraph" }
}
Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n`n<p>The default changed</p><p>from null to missing.</p>"
Assert-ReleaseEntry 'v1.2.3' '1.2.3' "$good`n- The pointer used<br/>to locate each conflict is included in the result.`n- The value changed<br/>from null to missing is reported as a deletion."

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
