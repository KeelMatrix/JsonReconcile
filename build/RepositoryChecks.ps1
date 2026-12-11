# Functions used by both ordinary package validation and tag validation.
function Assert-ReleaseReadme([string]$markdown, [string]$source, [switch]$RequireInstallHeading) {
    $document = ConvertFrom-Markdown -InputObject $markdown
    if ($document.Html -match '<img\b[^>]*(?:alt="Status: Unreleased"|img\.shields\.io/badge/Status-Unreleased-yellow)') {
        throw "Unreleased marker in $source."
    }

    $foundInstall = $false
    foreach ($block in Get-ReleaseTextBlocks $document.Html) {
        $text = ($block.Text -replace '\s+', ' ').Trim()
        if ($text.Contains('The NuGet package is not available at this time.', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Unreleased marker in $source."
        }
        if ($block.HeadingLevel) {
            if ($text -eq 'Installation (Coming Soon)') { throw "Unreleased marker in $source." }
            if ($block.HeadingLevel -eq 2 -and $text -eq 'Install') { $foundInstall = $true }
        }
    }
    if ($RequireInstallHeading -and !$foundInstall) {
        throw "Expected an Install heading in $source."
    }
}

function Assert-ReleaseReadmes([string]$rootMarkdown, [IO.Compression.ZipArchiveEntry]$packedReadme) {
    Assert-ReleaseReadme $rootMarkdown 'root README' -RequireInstallHeading
    $reader = [IO.StreamReader]::new($packedReadme.Open())
    try { Assert-ReleaseReadme $reader.ReadToEnd() 'packed README' } finally { $reader.Dispose() }
}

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

# Read the same rendered markup for native Markdown and embedded HTML. Keep
# explicit breaks inside a paragraph, independent of newlines in the HTML source.
function Get-ReleaseTextBlocks([string]$html) {
    $text = [Text.StringBuilder]::new()
    $level = 0
    $skip = ''
    $position = 0
    while ($position -lt $html.Length) {
        $start = $html.IndexOf('<', $position)
        if ($start -lt 0) { $start = $html.Length }
        if (!$skip -and $start -gt $position) {
            $words = [Net.WebUtility]::HtmlDecode($html.Substring($position, $start - $position))
            [void]$text.Append(($words -replace '\s+', ' '))
        }
        if ($start -eq $html.Length) { break }
        $slice = [Markdig.Helpers.StringSlice]::new($html, $start, $html.Length - 1)
        $tag = ''
        if (![Markdig.Helpers.HtmlHelper]::TryParseHtmlTag([ref]$slice, [ref]$tag)) {
            if (!$skip) { [void]$text.Append('<') }
            $position = $start + 1
            continue
        }
        $position = $slice.Start
        if ($tag -notmatch '^<(/?)([a-zA-Z][\w-]*)\b') { continue }
        $closing = $Matches[1] -eq '/'
        $name = $Matches[2]
        if ($skip) {
            if ($closing -and $name -eq $skip) { $skip = '' }
            continue
        }
        if ($name -eq 'br') {
            [void]$text.Append("`n")
            continue
        }
        if ($name -notmatch '^(?:h[1-6]|p|div|li|ul|ol|blockquote|hr|pre|script|style|section|article|details|summary|tr|td|th|dl|dt|dd)$') { continue }
        if ($text.Length) {
            [pscustomobject]@{ HeadingLevel = $level; Text = $text.ToString() }
            [void]$text.Clear()
        }
        $level = 0
        if (!$closing) {
            if ($name -match '^h([1-6])$') { $level = [int]$Matches[1] }
            if ($name -in 'pre','script','style') { $skip = $name }
        }
    }
    if ($text.Length) {
        [pscustomobject]@{ HeadingLevel = $level; Text = $text.ToString() }
    }
}

# Look for a change to the product, keeping ordinary descriptions such as
# "previously saved documents" and "a pointer used to locate a value" valid.
function Test-ReleaseRepairHistory([string]$text) {
    $temporal = '(?:now|no longer(?! than\b)|previously|formerly)'
    $repair = '(?:fixed|fixes|corrected|resolved|addressed)'
    $transition = "(?:$temporal|used to|changed from)"
    # A product or its behavior can change between builds. A pointer "used to
    # locate" a conflict or an input that "changed from" null describes caller data.
    $productNoun = '(?:reconciler|reconciliation|library|engine|package|implementation|tool|defaults?|results?)'
    $clauseStart = '(?:^|[(,]\s*|\b(?:and|but|whereas) )'
    $determiner = '(?:the|this|its|our)'
    $subject = "(?:we|it|(?:KeelMatrix\.)?JsonReconcile|(?:$determiner (?:[\w-]+ )*)?$productNoun)"
    $fault = '(?:bugs?|defects?|issues?|regressions?|errors?|crash(?:es)?|failures?|workarounds?|limitations?|incorrect|wrong|lost|loss|off-by-one)'

    foreach ($clause in $text -split '(?:[.!?;:]\s+|\s*[—–]\s*)') {
        if ($clause -notmatch "\b(?:$transition|$repair|this removes)\b") { continue }

        # An explicit comparison to an unpublished implementation can occur anywhere in the clause.
        if ($clause -match '\b(?:unpublished|pre-release|earlier|previous|prior|old) (?:build|implementation|release|version)s?\b' -or
            $clause -match '\bthis (?:removes|fixes) (?:the |an? )?(?:old|previous|prior|earlier)\b' -or
            $clause -match "\bthis (?:removes|fixes)\b.*\b$fault\b") { return $true }

        # A repair verb with a fault as its object or subject, including passive voice.
        if ($clause -match "\b$repair (?:(?:an?|the|this|previous|prior|earlier|known|potential) )*$fault\b" -or
            $clause -match "\b$fault\b.*\b(?:was|were|been) $repair\b") { return $true }

        # Adverbs and verbs on a product predicate, including passive descriptions.
        if ($clause -match "$clauseStart$subject (?:\(\s*)?(?:$transition|$repair)\b" -or
            $clause -match '\(\s*(?:previously|formerly|now),' -or
            $clause -match "$clauseStart$determiner [\w-]+ (?:$temporal|$repair)\b" -or
            $clause -match "\b(?:is|are|was|were|can|will|has|have|had) $temporal\b" -or
            $clause -match "\b(?:$temporal|used to) (?:silently|incorrectly|erroneously|fail(?:s|ed)? to|crash(?:es|ed)?|disappear(?:s|ed)?)\b" -or
            $clause -match "\b(?:but|and) $temporal\b" -or
            $clause -match "\b$transition\b.*\b(?:instead of|rather than|whereas)\b") { return $true }

        # At the start of a clause a participle can also modify its subject
        # ("Resolved conflicts can ...", "Previously saved documents are ...").
        if ($clause -match '^fixed (?:size|width|length|precision|limits?|budgets?)\b' -or
            $clause -match '^(?:previously|formerly|fixed|corrected|resolved|addressed) (?:[\w-]+ )+(?:can|may|must|is|are|has|have)\b') { continue }
        if ($clause -match "^(?:$transition|$repair)(?:\s|,|$)") { return $true }
    }
    return $false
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
    $finalStatus = '^(?:final|finalized|released|published)\.?$'
    $provisionalMarker = '^(?:(?:draft|pending|planned|unreleased|unpublished|TBD)(?: (?:release|publication))?|not (?:yet )?(?:published|released))\.?$'
    for ($i = $blocks.IndexOf($target[0].Block) + 1; $i -lt $blocks.Count; $i++) {
        $block = $blocks[$i]
        if ($block -is [Markdig.Syntax.HeadingBlock]) {
            if ($block.Level -le 2) { break }
            $content = $changelog.Substring($block.Span.Start, $block.Span.Length)
            if ($inAdded -or $content.Trim() -cne '### Added') { throw 'Expected a single Added section.' }
            $inAdded = $true
        } elseif ($block -is [Markdig.Syntax.ListBlock]) {
            if (!$inAdded -or $block.IsOrdered) { throw 'Expected capability bullets under Added.' }
        }
        $writer = [IO.StringWriter]::new()
        $renderer = [Markdig.Renderers.HtmlRenderer]::new($writer)
        [void]$renderer.Render($block)
        foreach ($paragraph in Get-ReleaseTextBlocks $writer.ToString()) {
            if (Test-ReleaseRepairHistory (($paragraph.Text -replace '\s+', ' ').Trim())) {
                throw 'Describe the released capability without unpublished repair history.'
            }
            foreach ($line in $paragraph.Text -split '\r?\n') {
                $text = ($line -replace '\s+', ' ').Trim()
                if ($text -match '^Release status\s*:\s*(.*)$') {
                    if ($Matches[1] -notmatch $finalStatus) { throw 'Expected a final release status.' }
                } elseif ($text -match $provisionalMarker) {
                    throw 'Expected a final release status.'
                } elseif ($block -is [Markdig.Syntax.ListBlock] -and !$paragraph.HeadingLevel -and $text -and $text -notmatch $finalStatus) {
                    $hasBullet = $true
                }
            }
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
