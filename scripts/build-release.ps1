param(
    [string]$Version = '3.0.2',
    [string]$OutputDir = '',
    [switch]$SkipBuild,
    [switch]$AllowTestVersion
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$'){throw 'Use a SemVer package version.'}
$winuiProj=Join-Path $root 'AudioSwitcher.WinUI\AudioSwitcher.WinUI.csproj'
$projText=Get-Content -LiteralPath $winuiProj -Raw
$sourceVersion=[regex]::Match($projText,'<InformationalVersion>([^<]+)</InformationalVersion>').Groups[1].Value
if(-not $AllowTestVersion -and $Version -ne $sourceVersion){throw "Package version ($Version) must match committed InformationalVersion ($sourceVersion). Use -AllowTestVersion only for isolated smoke tests."}
if(-not $OutputDir){$OutputDir=Join-Path $root 'artifacts\velopack'}
$OutputDir=[IO.Path]::GetFullPath($OutputDir)

$dotnet='dotnet'
$localDotnet=Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if((Test-Path -LiteralPath $localDotnet) -and ((& $localDotnet --list-sdks 2>&1 | Out-String) -match '^10\.')){
    $dotnet=$localDotnet
}

$stage=Join-Path $root ('artifacts\publish-'+$Version+'-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage,$OutputDir -Force | Out-Null

if(-not $SkipBuild){
    & $dotnet publish $winuiProj -c Release -r win-x64 -o $stage --nologo
    if($LASTEXITCODE -ne 0){throw 'WinUI 3 Release publish failed.'}
} else {
    $prebuilt=Join-Path $root 'AudioSwitcher.WinUI\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish'
    if(-not (Test-Path -LiteralPath $prebuilt)){throw "SkipBuild specified but publish directory not found: $prebuilt"}
    Copy-Item -Path (Join-Path $prebuilt '*') -Destination $stage -Recurse -Force
}

foreach($name in @('LICENSE','README.md','NOTICE.md','CHANGELOG.md')){
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage -Force
}
Copy-Item -LiteralPath (Join-Path $root 'FortyOne.AudioSwitcher\Resources\AudioSwitcher.ico') -Destination $stage -Force

$prevDotnetRoot=$env:DOTNET_ROOT
try {
    if(Test-Path 'C:\Program Files\dotnet\shared\Microsoft.NETCore.App'){
        $env:DOTNET_ROOT='C:\Program Files\dotnet'
    }
    & vpk pack --packId Gavinc.AudioSwitcher --packVersion $Version --packDir $stage --mainExe AudioSwitcher.exe `
        --packTitle AudioSwitcher --packAuthors 'gavinc contributors, original Audio Switcher contributors' `
        --runtime win-x64 --channel win --noPortable --shortcuts StartMenuRoot `
        --icon (Join-Path $root 'FortyOne.AudioSwitcher\Resources\AudioSwitcher.ico') `
        --releaseNotes (Join-Path $root 'CHANGELOG.md') --outputDir $OutputDir
    if($LASTEXITCODE -ne 0){throw 'Velopack packaging failed.'}
} finally {
    $env:DOTNET_ROOT=$prevDotnetRoot
}

$hashes=Get-ChildItem -LiteralPath $OutputDir -File | Where-Object Name -ne 'SHA256SUMS.txt' |
    ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$_.Name }
$hashes | Set-Content -LiteralPath (Join-Path $OutputDir 'SHA256SUMS.txt') -Encoding ascii
Get-ChildItem -LiteralPath $OutputDir -File | Select-Object Name,Length
