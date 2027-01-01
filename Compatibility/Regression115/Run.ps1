#Requires -Version 7.0
param(
    [string]$SourceRoot = (Join-Path $PSScriptRoot '..\..'),
    [ValidateSet('current','anchor','1.0.9','1.0.10','1.0.11')]
    [string]$Case = 'current',
    [string]$ModZip
)
$ErrorActionPreference = 'Stop'
$SourceRoot = (Resolve-Path -LiteralPath $SourceRoot).Path
$props = ([xml](Get-Content -Raw -LiteralPath "$SourceRoot\local.props")).Project.PropertyGroup
$game = $props.STS2GamePath
$editor = $props.GodotExePath -replace '\.exe$', '_console.exe'
$packages = Join-Path (Split-Path $editor) 'GodotSharp\Tools\nupkgs'
if ((Get-Content -Raw "$game\release_info.json" | ConvertFrom-Json).version -ne 'v0.115.0') {
    throw 'These regression fixtures target v0.115.0.'
}
$root = Join-Path $SourceRoot "obj\regression115\$Case"
if ($ModZip) {
    if ($Case -ne 'current') {throw 'Use -ModZip only for the current case.'}
    $ModZip = (Resolve-Path -LiteralPath $ModZip).Path
    $root = Join-Path $root (Get-FileHash -LiteralPath $ModZip).Hash.Substring(0,12)
}
$version = ([xml](Get-Content -LiteralPath "$SourceRoot\StatTheRelics.csproj" -Raw)).SelectSingleNode('/Project/PropertyGroup/ModVersion').InnerText
$stage = "$root\StatTheRelics"
$probe = "$root\probe"
New-Item -ItemType Directory -Force -Path $stage,$probe | Out-Null
if ($ModZip) {
    Expand-Archive -LiteralPath $ModZip -DestinationPath $root -Force
    $manifest = Get-Content -LiteralPath "$stage\mod_manifest.json" -Raw | ConvertFrom-Json
    if ($manifest.id -ne 'StatTheRelics' -or $manifest.version -cne $version) {
        throw "Expected StatTheRelics $version, received $($manifest.id) $($manifest.version)"
    }
    foreach ($item in 'StatTheRelics.dll','StatTheRelics.pck','mod_manifest.json','localization') {
        if (!(Test-Path -LiteralPath "$stage\$item")) {throw "Missing $item in current ZIP"}
    }
} elseif ($Case -in 'current','anchor') {
    dotnet build "$SourceRoot\StatTheRelics.csproj" -t:Compile -p:NuGetAudit=false "-p:ModsOutputDir=$stage" "-p:GodotProject=$root\godot" -v:q
    if ($LASTEXITCODE) {throw 'Mod compilation failed'}
    Copy-Item "$SourceRoot\obj\Debug\net9.0\StatTheRelics.dll" $stage -Force
    Copy-Item "$SourceRoot\localization" $stage -Recurse -Force
} else {
    $digests = @{
        '1.0.9'  = 'D0578FF1761C97F0A73D1BF5B66C1F4C3495D55D7D4A015E44D6289BE2565DCE'
        '1.0.10' = '73A5E97180D3B7902C391F15476A366C4A4C7A63CBD129CF964759F4AA0B29A1'
        '1.0.11' = '5F3A95912D25015F8D20B4F94E34C9594186773DAA9326979477FE85D3E4E235'
    }
    $archive = @("$SourceRoot\StatTheRelics_v$Case.zip","$SourceRoot\obj\release-v$Case\StatTheRelics_v$Case.zip") |
        Where-Object { (Test-Path -LiteralPath $_) -and (Get-FileHash -LiteralPath $_).Hash -eq $digests[$Case] } |
        Select-Object -First 1
    if (!$archive) {throw "No ZIP matching the GitHub release digest for $Case"}
    Expand-Archive -LiteralPath $archive -DestinationPath $root -Force
}
foreach ($name in 'Probe.cs','Probe.csproj','main.tscn','project.godot') {
    Copy-Item "$PSScriptRoot\$name" $probe -Force
}
$feed = [Security.SecurityElement]::Escape($packages)
Set-Content "$probe\NuGet.Config" ('<configuration><packageSources><clear/><add key="godot" value="'+$feed+'"/></packageSources></configuration>')
$oldRoot = $env:DOTNET_ROOT
$old64 = $env:DOTNET_ROOT_X64
$oldGame = $env:RELIC_TEST_DATA
Push-Location $probe
try {
    $env:RELIC_TEST_DATA = "$game\data_sts2_windows_x86_64"
    dotnet build Probe.csproj -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE) {throw 'Probe compilation failed'}
    $loadedDll = "$probe\.godot\mono\temp\bin\Debug\StatTheRelics.dll"
    if ((Get-FileHash -LiteralPath $loadedDll).Hash -ne (Get-FileHash -LiteralPath "$stage\StatTheRelics.dll").Hash) {
        throw 'The test project copied a different assembly from the selected build.'
    }
    Copy-Item "$stage\localization" "$probe\.godot\mono\temp\bin\Debug" -Recurse -Force

    # Godot's LatestMajor policy otherwise selects .NET 10, unsupported by this game build's Harmony.
    $dotnet = Split-Path (Get-Command dotnet).Source
    $runtime = Get-ChildItem "$dotnet\shared\Microsoft.NETCore.App" -Directory -Filter '9.0.*' |
        Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
    if (!$runtime) {throw 'Install the .NET 9 runtime first.'}
    $net = "$SourceRoot\obj\regression115\net9"
    foreach ($part in 'host\fxr','shared\Microsoft.NETCore.App') {
        New-Item -ItemType Directory -Force "$net\$part" | Out-Null
        if (!(Test-Path "$net\$part\$($runtime.Name)")) {
            Copy-Item "$dotnet\$part\$($runtime.Name)" "$net\$part" -Recurse
        }
    }
    Copy-Item "$dotnet\dotnet.exe" $net -Force
    $env:DOTNET_ROOT = $env:DOTNET_ROOT_X64 = $net
    $lines = & $editor --headless --path $probe --quit-after 150 --log-file "$root\godot.log" 2>&1
    $code = $LASTEXITCODE
    $lines | Set-Content "$root\results.log"
    $lines | Where-Object {$_ -match '^(CHECK |FAIL )'}
    if ($code -or $lines -notcontains 'CHECK finished') {throw "Probe failed. See $root\results.log"}
    if ($lines -match '^CHECK (pipeline error|anchor error)|^FAIL |initialization failed') {throw "Fixture failed. See $root\results.log"}
    $expect = @('CHECK StrikeRegent reached Damage amount=6','CHECK draw=7 extra=2','CHECK anchor grant=10 block=10')
    if ($Case -eq '1.0.9') {
        if (!($lines -match 'Strike error System.NullReferenceException') -or !($lines -match 'ConductorsBatonPatch.Postfix')) {
            throw 'The expected missing-state exception did not reproduce'
        }
    } else {
        $expect += 'CHECK replaced damage sameTask=True success=True','CHECK StrikeRegent played OK'
    }
    if ($Case -in '1.0.9','1.0.10') {
        $expect += 'CHECK history A HP Loss Prevented: 16','CHECK history A after B HP Loss Prevented: 0'
    } else {
        $expect += 'CHECK history A after B HP Loss Prevented: 16','CHECK selection initialReads=0 values=16/4/16 reads=2'
    }
    if ($ModZip) {
        $expect += "CHECK build $($manifest.version).0"
    }
    if ($Case -eq 'current') {
        $expect += 'CHECK rod previews=0','CHECK rod final=16','CHECK boot=3','CHECK remnant=7',
            'CHECK pipeline preview hp=60 counter=0','CHECK pipeline applied hp=55 counter=2',
            'CHECK fallback plain=1','CHECK fallback both=2','CHECK HappyFlower energy=5 flash=0 totalEnergy=5',
            'CHECK FakeHappyFlower energy=3 flash=0 totalEnergy=8','CHECK blocked=3',
            'CHECK blocked + queries, zero, fractional=5','CHECK polls=90 reads=0','CHECK unselected=0','CHECK restored=17 reads=1'
        $expect += 'CHECK fractional boot=3 actual=3 remnant=7 actual=7',
            'CHECK suppressed HappyFlower actual=0 tracked=0','CHECK suppressed FakeHappyFlower actual=0 tracked=0',
            'CHECK blocked after other blocker=5','CHECK absent player hidden=True','CHECK mixed missing hidden=True',
            'CHECK stored zero HP Loss Prevented: 0','CHECK legacy HP Loss Prevented: 9',
            'CHECK first store=17 reads=2/0','CHECK second store=23 reads=2/1'
        $expect += 'CHECK missing sidecar=0','CHECK same save retained=11','CHECK unregistered save=0'
        $expect += 'CHECK delayed and cancelled=2','CHECK stale flower=0'
        $expect += 'CHECK combined remFirst=False hp=40 rod=1 remnant=6',
            'CHECK combined remFirst=True hp=41 rod=1 remnant=7',
            'CHECK doubled HappyFlower actual=2 tracked=2','CHECK doubled FakeHappyFlower actual=2 tracked=2'
        $header = '[purple][StatTheRelics][/purple] | '
        $modRow = "[gold]Mod[/gold]  1.0.9 → $version"
        $gameRow = '[gold]Game[/gold]  v0.113.1 → v0.115.0'
        $warning = ' | Stats may be off.'
        $notice = " |  | $modRow | $gameRow$warning"
        $pear = "${header}Max HP Gained: 10"
        $expect += "CHECK archive pear $pear$notice",
            "CHECK archive parsed [StatTheRelics] | Max HP Gained: 10 |  | Mod  1.0.9 → $version | Game  v0.113.1 → v0.115.0$warning",
            "CHECK archive game only $pear |  | $gameRow$warning",
            "CHECK archive mod only $pear |  | $modRow$warning",
            "CHECK archive build only $pear |  | [gold]Game[/gold]  v0.115.0 (build differs)$warning",
            "CHECK archive match $pear", "CHECK archive legacy match $pear",
            "CHECK archive missing $pear |  | [gold]Mod[/gold]  Unknown → $version | [gold]Game[/gold]  Unknown → v0.115.0$warning",
            'CHECK archive resaved 1.0.9 v0.113.1 older',
            "CHECK archive old fiddle ${header}Extra Draws: 8$notice",
            "CHECK archive text ${header}Relic Offered: | Pear$notice",
            "CHECK archive flash only ${header}Flashes: 4$notice",
            "CHECK archive unknown ${header}Old stat: 0 | Old name: Echo$notice",
            "CHECK archive count only ${header}Cards Removed: 2$notice",
            "CHECK archive list ${header}Cards Removed: | Strike, Defend$notice",
            "CHECK archive layout ${header}0 Cost: 1 | 1 Cost: 1 | 2 Cost: 1 | 3 Cost: 1 | Average Cost: 1.50$notice",
            "CHECK archive pear zhs ${header}获得的最大生命值: 10 |  | [gold]模组[/gold]  1.0.9 → $version | [gold]游戏[/gold]  v0.113.1 → v0.115.0 | 数据可能不准。",
            "CHECK archive mod only zhs ${header}获得的最大生命值: 10 |  | [gold]模组[/gold]  1.0.9 → $version | 数据可能不准。",
            "CHECK current pear $pear", "CHECK resumed pear $pear$notice",
            'CHECK pear export flash=False', 'CHECK resumed missing hidden=True', 'CHECK original flash preserved=True'
        if ($lines -match 'HoverTipPatch failed|using Flash fallback|initialization failed') {throw 'Unexpected fallback or patch failure'}
    } else {
        if (!($lines -match 'HoverTipPatch failed.*CanonicalModelException')) {throw 'Expected the preview exception'}
        if (($lines -match 'HappyFlower; using Flash fallback').Count -ne 2) {throw 'Expected two flower patch failures'}
        $expect += 'CHECK rod previews=1384','CHECK rod final=1416','CHECK boot=9','CHECK remnant=21',
            'CHECK pipeline preview hp=60 counter=12','CHECK pipeline applied hp=55 counter=16',
            'CHECK blocked=0','CHECK polls=90 reads=90','CHECK restored=17 reads=90'
        if ($Case -eq 'anchor') {
            $expect += 'CHECK anchor preview=0','CHECK anchor spent=3 block=7','CHECK anchor after expiry=3'
        }
    }
    foreach ($item in $expect) {
        if ($lines -notcontains $item) {throw "Expected '$item'. See $root\results.log"}
    }
    Write-Output "PASS $Case ($root\results.log)"
} finally {
    Pop-Location
    $env:DOTNET_ROOT = $oldRoot
    $env:DOTNET_ROOT_X64 = $old64
    $env:RELIC_TEST_DATA = $oldGame
}
