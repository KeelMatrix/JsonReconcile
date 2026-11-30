# Functions used by both ordinary package validation and tag validation.
function Assert-Classification($manifest, $projects) {
    $id = 'KeelMatrix.JsonReconcile'
    $url = 'https://github.com/KeelMatrix/JsonReconcile'
    $packages = @($projects | Where-Object IsPackable -eq 'true')
    $entry = $manifest.packages[$id]
    if ($manifest.schemaVersion -ne 1 -or $manifest.Count -ne 2 -or $manifest.packages.Count -ne 1 -or
        $entry.Count -ne 2 -or $entry.visibility -cne 'public-product' -or $entry.role -cne 'primary' -or
        $packages.Count -ne 1 -or $packages[0].PackageId -cne $id) { throw 'Unexpected package classification.' }
    $meta = $packages[0]
    $sentinels = @($meta.PackageTags.Split(';') | Where-Object { $_ -in @(
        'keelmatrix-public-product','keelmatrix-internal-package','keelmatrix-primary','keelmatrix-component') })
    if ((Compare-Object @('keelmatrix-public-product','keelmatrix-primary') $sentinels -CaseSensitive) -or
        $meta.PackageProjectUrl -cne $url -or $meta.RepositoryUrl -cne $url -or $meta.RepositoryType -cne 'git') {
        throw 'Website classification or source repository disagrees with the shipping project.'
    }
}

function Assert-ReleaseEntry([string]$tag, [string]$version, [string]$changelog) {
    if ($tag -cne "v$version" -or $version -cnotmatch '^\d+\.\d+\.\d+$') { throw 'Release tag and package version disagree.' }
    $sections = [regex]::Matches($changelog, '(?ms)^## (?!#)(?<heading>[^\r\n]+)\r?\n(?<body>.*?)(?=^## |\z)')
    $released = @($sections | Where-Object { $_.Groups['heading'].Value -cne 'Unreleased' })
    $pattern = '^\[?' + [regex]::Escape($version) + '\]? - (?<date>\d{4}-\d{2}-\d{2})$'
    if (!$released -or $released[0].Groups['heading'].Value -cnotmatch $pattern) { throw 'Expected a finalized version and release date.' }
    $date = [datetime]::ParseExact($Matches.date, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture)
    if ($date.Date -gt [datetime]::UtcNow.Date) { throw 'Release date lies in the future.' }
    $body = $released[0].Groups['body'].Value
    if ($body -notmatch '(?m)^### Added\s*$' -or $body -notmatch '(?m)^- \S' -or
        $body -match '(?m)^### (?!Added\s*$)' -or $body -match '(?i)\b(now|no longer|previously|formerly|used to|fixed|fixes|corrected|resolved|addressed|this removes|this fixes|changed from|planned|unreleased|TBD)\b') {
        throw 'Expected finalized first-release capabilities under Added.'
    }
}

function Assert-IdeIgnores([string]$root) {
    $paths = @('.vs/cache', '.vscode/settings.json', '.idea/workspace.xml', 'src/local.user', 'src/local.suo',
        'src/local.userprefs', 'tests/TestResults/run.trx', 'src/trace.log', 'src/local.cache', 'src/Properties/launchSettings.json')
    foreach ($path in $paths) {
        git -C $root -c core.excludesFile= check-ignore -q --no-index -- $path
        if ($LASTEXITCODE -ne 0) { throw "Generated file is visible to git: $path" }
    }
}
