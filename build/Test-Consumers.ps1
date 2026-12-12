#Requires -Version 7.4
param([Parameter(Mandatory)][string]$Feed, [string]$ScratchRoot = [IO.Path]::GetTempPath(), [switch]$MeasureResources)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:KEELMATRIX_NO_TELEMETRY = '1'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$scratch = (Resolve-Path -LiteralPath $ScratchRoot).Path
$work = (New-Item -ItemType Directory -Path (Join-Path $scratch ("jr-" + [guid]::NewGuid().ToString('N')))).FullName
$cache = Join-Path $work 'packages'
$id = 'KeelMatrix.JsonReconcile'
try {
    # A new package cache and exact source mapping prevent a published or cached build from satisfying the smoke test.
    $config = [xml]'<configuration><packageSources><clear/><add key="local" value="."/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources><packageSourceMapping><packageSource key="local"><package pattern="KeelMatrix.JsonReconcile"/></packageSource><packageSource key="nuget.org"><package pattern="*"/></packageSource></packageSourceMapping></configuration>'
    $config.configuration.packageSources.add[0].SetAttribute('value', (Resolve-Path $Feed).Path)
    $config.Save("$work/NuGet.config")
    Copy-Item "$root/global.json" $work
    Copy-Item "$root/Directory.Build.props" $work
    $projects = @('tests/TelemetryDelivery','samples/QuickStart','samples/ConditionalSave',"tests/$id.Tests")
    if ($MeasureResources) { $projects += 'tests/Resources' }
    foreach ($source in $projects) {
        $name = Split-Path -Leaf $source
        $dir = (New-Item -ItemType Directory "$work/$name").FullName
        Copy-Item "$root/$source/*.cs","$root/$source/*.csproj" $dir
        $project = "$dir/$name.csproj"
        $restoreArgs = @()
        if ($name -eq "$id.Tests") {
            Copy-Item "$root/$source/tests.runsettings" $dir
            $restoreArgs = @('-p:TestPackage=true')
        }
        dotnet restore $project --configfile "$work/NuGet.config" --packages $cache @restoreArgs
        if ($name -eq "$id.Tests") {
            dotnet test $project -c Release --no-restore @restoreArgs
        } elseif ($name -eq 'TelemetryDelivery') {
            dotnet build $project -c Release --no-restore
            $probe = "$dir/bin/Release/net10.0/TelemetryDelivery.dll"
            foreach ($case in 'Merged','Conflict','Controls') {
                $off = dotnet $probe opt-out $case | ConvertFrom-Json
                $blocked = dotnet $probe blocked $case | ConvertFrom-Json
                if ($off.Attempts -ne 0 -or $off.Digest -cnotmatch '^[0-9A-F]{64}$' -or $blocked.Digest -cne $off.Digest) {
                    throw "$case failed opt-out or returned different results when delivery failed."
                }
                if (($case -eq 'Controls' -and $blocked.Attempts -ne 0) -or
                    ($case -ne 'Controls' -and $blocked.Attempts -lt 2)) {
                    throw "Unexpected delivery count for $case."
                }
                Write-Host "$case matched on first and repeated calls. Loopback HTTP 503 responses: $($blocked.Attempts)."
            }
        } else {
            dotnet run --project $project -c Release -f net10.0 --no-restore
            if ($IsWindows -and $name -eq 'QuickStart') {
                dotnet run --project $project -c Release -f net481 --no-restore
            }
        }
    }
} finally {
    $resolved = (Resolve-Path -LiteralPath $work).Path
    if ((Split-Path -Parent $resolved) -eq $scratch.TrimEnd([IO.Path]::DirectorySeparatorChar) -and
        (Split-Path -Leaf $resolved) -match '^jr-[a-f0-9]{32}$') {
        Remove-Item -Recurse -Force -LiteralPath $resolved
    }
}
