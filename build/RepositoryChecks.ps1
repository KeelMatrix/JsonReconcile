# Functions used by both ordinary package validation and tag validation.
function Assert-Classification([string]$manifestJson, $projects) {
    $id = 'KeelMatrix.JsonReconcile'
    $url = 'https://github.com/KeelMatrix/JsonReconcile'
    $packages = @($projects | Where-Object IsPackable -eq 'true')
    $document = [System.Text.Json.JsonDocument]::Parse($manifestJson)
    try {
        $manifest = $document.RootElement
        $map = $manifest.GetProperty('packages')
        $entry = $map.GetProperty($id)
        if (@($manifest.EnumerateObject()).Count -ne 2 -or $manifest.GetProperty('schemaVersion').GetInt32() -ne 1 -or
            @($map.EnumerateObject()).Count -ne 1 -or @($entry.EnumerateObject()).Count -ne 2 -or
            $entry.GetProperty('visibility').GetString() -cne 'public-product' -or $entry.GetProperty('role').GetString() -cne 'primary') {
            throw 'Unexpected package classification.'
        }
    } finally { $document.Dispose() }
    if ($packages.Count -ne 1 -or $packages[0].PackageId -cne $id) { throw 'Unexpected shipping project.' }
    $meta = $packages[0]
    $sentinels = @(($meta.PackageTags -split '[;\s]+') | Where-Object { $_ -in @(
        'keelmatrix-public-product','keelmatrix-internal-package','keelmatrix-primary','keelmatrix-component') })
    if ((Compare-Object @('keelmatrix-public-product','keelmatrix-primary') $sentinels -CaseSensitive) -or
        $meta.PackageProjectUrl -cne $url -or $meta.RepositoryUrl -cne $url -or $meta.RepositoryType -cne 'git') {
        throw 'Website classification or source repository disagrees with the shipping project.'
    }
}

function Assert-ReleaseEntry([string]$tag, [string]$version, [string]$changelog) {
    if ($tag -cne "v$version" -or $version -cnotmatch '^\d+\.\d+\.\d+$') { throw 'Release tag and package version disagree.' }
    $blocks = (ConvertFrom-Markdown -InputObject $changelog).Tokens
    $released = @(foreach ($block in $blocks) {
        if ($block.Level -ne 2) { continue }
        $heading = $changelog.Substring($block.Span.Start, $block.Span.Length).Trim()
        if ($heading -cnotmatch '^##[ \t]+(?:\[Unreleased\]|Unreleased)$') {
            [pscustomobject]@{ Heading = $heading; Block = $block }
        }
    })
    $escapedVersion = [regex]::Escape($version)
    $target = @($released | Where-Object { $_.Heading -match "(?<![\w.])$escapedVersion(?![\w.])" })
    $pattern = "^##[ \t]+(?:\[$escapedVersion\]|$escapedVersion) - (?<date>\d{4}-\d{2}-\d{2})$"
    if ($target.Count -ne 1 -or $target[0] -ne $released[0] -or $target[0].Heading -cnotmatch $pattern) {
        throw 'Expected one finalized entry for the tagged version at the top of the release history.'
    }
    $date = [datetime]::ParseExact($Matches.date, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture)
    if ($date.Date -gt [datetime]::UtcNow.Date) { throw 'Release date lies in the future.' }
    $inAdded = $false
    $hasBullet = $false
    for ($i = $blocks.IndexOf($target[0].Block) + 1; $i -lt $blocks.Count; $i++) {
        $block = $blocks[$i]
        $content = $changelog.Substring($block.Span.Start, $block.Span.Length)
        if ($block -is [Markdig.Syntax.HeadingBlock]) {
            if ($block.Level -le 2) { break }
            if ($inAdded -or $content.Trim() -cne '### Added') { throw 'Expected a single Added section.' }
            $inAdded = $true
        } elseif ($block -is [Markdig.Syntax.ListBlock]) {
            if (!$inAdded -or $block.IsOrdered) { throw 'Expected capability bullets under Added.' }
            if ($content -match '(?m)^ {0,3}[-*+][ \t]+\S') { $hasBullet = $true }
        }
        if ($content -match '\b(now|no longer|previously|formerly|used to|fixed|fixes|corrected|resolved|addressed|this removes|this fixes|changed from|planned|unreleased|unpublished|not\s+(?:yet\s+)?(?:published|released)|TBD)\b' -or
            $content -match '(?im)^[ \t]*(?:[-*+][ \t]+)?(?:draft|pending)(?:[. \t]*$|[ \t]+(?:release|publication)\b)' -or
            $content -match '(?im)^[ \t]*(?:[-*+][ \t]+)?Release status:(?![ \t]*(?:final|finalized|released|published)\.?[ \t]*\r?$)') {
            throw 'Expected finalized first-release capabilities under Added.'
        }
    }
    if (!$hasBullet) { throw 'Expected a nonempty capability list under Added.' }
}

function Assert-RepositoryIgnores([string]$root) {
    $paths = @('.vs/cache', '.vscode/settings.json', '.idea/workspace.xml', 'src/local.user', 'src/local.suo',
        'src/local.userprefs', 'tests/TestResults/run.trx', 'src/trace.log', 'src/local.cache', 'src/Properties/launchSettings.json',
        'output.nupkg', 'drop/package.nupkg', 'output.snupkg', 'drop/package.snupkg', 'local-feed/index.json',
        '.env', '.env.local', 'src/.env.production', 'keelmatrix.telemetry.json', 'src/keelmatrix.telemetry.json',
        'coverage/index.html', 'coverage.xml', 'tests/coverage.cobertura.xml', 'tests/coverage.json', 'lcov.info',
        'tests/run.coverage', 'run.coveragexml',
        '.DS_Store', 'src/.DS_Store', 'Thumbs.db', 'src/Desktop.ini')
    $visible = @('.env.example','samples/.env.example','src/KeelMatrix.JsonReconcile/JsonReconciler.cs')
    $ignored = @(git -C $root -c core.excludesFile= check-ignore --no-index -- @paths @visible)
    if ($LASTEXITCODE -ne 0 -or (Compare-Object $paths $ignored -CaseSensitive)) { throw 'Unexpected repository ignore rules.' }
}
