param(
    [string]$Version = '2.0.1',
    [string]$OutputDir = '',
    [switch]$SkipBuild,
    [switch]$AllowTestVersion
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$'){throw 'Use a SemVer package version.'}
$assemblyInfo=Get-Content -LiteralPath (Join-Path $root 'FortyOne.AudioSwitcher\Properties\AssemblyInfo.cs') -Raw
$sourceVersion=[regex]::Match($assemblyInfo,'AssemblyInformationalVersion\("([^"]+)"\)').Groups[1].Value
if(-not $AllowTestVersion -and $Version -ne $sourceVersion){throw 'Package version must match the committed source version. Use AllowTestVersion only for isolated update smoke tests.'}
if(-not $OutputDir){$OutputDir=Join-Path $root 'artifacts\velopack'}
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
if(-not $SkipBuild){
    dotnet build (Join-Path $root 'FortyOne.AudioSwitcher.sln') -c Release --nologo
    if($LASTEXITCODE -ne 0){throw 'Release build failed.'}
}
$stage=Join-Path $root ('artifacts\publish-'+$Version+'-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage,$OutputDir -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $root 'FortyOne.AudioSwitcher\bin\Release\net48') -File |
    ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $stage}
foreach($name in @('LICENSE','README.md','NOTICE.md','CHANGELOG.md')){
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage
}
Copy-Item -LiteralPath (Join-Path $root 'FortyOne.AudioSwitcher\Resources\AudioSwitcher.ico') -Destination $stage
& vpk pack --packId Gavinc.AudioSwitcher --packVersion $Version --packDir $stage --mainExe AudioSwitcher.exe `
    --packTitle AudioSwitcher --packAuthors 'gavinc contributors, original Audio Switcher contributors' `
    --runtime win-x64 --channel win --framework net48 --noPortable --shortcuts StartMenuRoot `
    --icon (Join-Path $root 'FortyOne.AudioSwitcher\Resources\AudioSwitcher.ico') `
    --releaseNotes (Join-Path $root 'CHANGELOG.md') --outputDir $OutputDir
if($LASTEXITCODE -ne 0){throw 'Velopack packaging failed.'}
$hashes=Get-ChildItem -LiteralPath $OutputDir -File | Where-Object Name -ne 'SHA256SUMS.txt' |
    ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$_.Name }
$hashes | Set-Content -LiteralPath (Join-Path $OutputDir 'SHA256SUMS.txt') -Encoding ascii
Get-ChildItem -LiteralPath $OutputDir -File | Select-Object Name,Length
