$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$type=$assembly.GetType('FortyOne.AudioSwitcher.ReleaseUpdates')
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
function Check($actual,$expected,$label){if($actual -ne $expected){throw "FAILED: $label"};'Passed: '+$label}
Check ($type.GetField('Repository',$flags).GetRawConstantValue()) 'https://github.com/gavinc/AudioSwitcher' 'Updates target the maintained fork'
Check ($type.GetField('PackageId',$flags).GetRawConstantValue()) 'Gavinc.AudioSwitcher' 'Package identity is separate from upstream and settings'
Check ($type.GetProperty('IsInstalled',$flags).GetValue($null,$null)) $false 'Loose builds do not claim managed update support'
Check ($type.GetProperty('CurrentVersion',$flags).GetValue($null,$null)) ($assembly.GetName().Version.ToString(3)) 'Development version matches release metadata'
Check ($assembly.GetName().Version.Major -ge 2) $true 'Assembly version identifies the maintained major release'
$main=$assembly.GetType('FortyOne.AudioSwitcher.Program').GetMethod('Main',$flags)
Check ($main.GetParameters()[0].ParameterType.FullName) 'System.String[]' 'Bootstrap accepts Velopack lifecycle arguments'
Check ($assembly.GetType('FortyOne.AudioSwitcher.AudioSwitcherService.AudioSwitcher') -eq $null) $true 'Retired SOAP client is excluded'
$resources=$assembly.GetType('FortyOne.AudioSwitcher.Properties.Resources')
Check ($resources.GetProperty('AutoUpdater',$flags) -eq $null) $true 'Retired embedded updater is not exposed'
