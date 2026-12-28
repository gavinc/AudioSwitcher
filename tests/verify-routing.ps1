$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$type=$assembly.GetType('FortyOne.AudioSwitcher.RoutingController')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$vd=$type.GetMethod('HasVirtualDesktopStream',$flags)
$steam=$type.GetMethod('HasSteamStream',$flags)
function Assert-Result($actual,$expected,$description){
    if($actual -ne $expected){throw "FAILED: $description"}
    "Passed: $description"
}
Assert-Result ($vd.Invoke($null,@(' TCP 192.168.1.2:38810 192.168.1.3:4000 ESTABLISHED 123',[string[]]@('123')))) $false 'Idle VD control connection does not select headset'
Assert-Result ($vd.Invoke($null,@(' TCP 192.168.1.2:38820 192.168.1.3:4000 ESTABLISHED 123',[string[]]@('123')))) $true 'Established VD streaming connection selects headset'
Assert-Result ($vd.Invoke($null,@(' TCP 192.168.1.2:38830 192.168.1.3:4000 ESTABLISHED 456',[string[]]@('123')))) $false 'Other processes do not activate VD routing'
Assert-Result ($vd.Invoke($null,@(' TCP 192.168.1.2:38820 192.168.1.3:4000 LISTENING 123',[string[]]@('123')))) $false 'Listening VD ports do not select headset'
$started=[datetime]'2026-12-28T10:00:00'
$start='[2026-12-28 10:01:00][1] >>> Starting desktop stream'
$stop='[2026-12-28 10:03:00][2] >>> Stopped desktop stream'
Assert-Result ($steam.Invoke($null,@($start,$started))) $true 'Active Steam stream pauses routing'
Assert-Result ($steam.Invoke($null,@(($start+[Environment]::NewLine+$stop),$started))) $false 'Stopped Steam stream releases routing'
Assert-Result ($steam.Invoke($null,@('[2026-12-27 10:01:00][1] >>> Starting desktop stream',$started))) $false 'Stale Steam session from an earlier process is ignored'
Assert-Result ($steam.Invoke($null,@('Game Recording - game stopped',$started))) $false 'Ordinary Steam game recording does not pause routing'

$ruleType=$assembly.GetType('FortyOne.AudioSwitcher.RoutingRule')
$settingsType=$assembly.GetType('FortyOne.AudioSwitcher.RoutingSettings')
Add-Type -AssemblyName System.Web.Extensions
$json=New-Object System.Web.Script.Serialization.JavaScriptSerializer
$old=$json.Deserialize('{"Enabled":true,"PauseForSteam":false,"UseBroadcast":true,"AmplifyBigscreen":true}',$settingsType)
Assert-Result ($old.Rules.Count) 0 'Legacy settings without rules cannot enforce machine-specific devices'
$defaults=[Activator]::CreateInstance($settingsType)
Assert-Result $defaults.Enabled $false 'Automatic routing is opt-in for new installations'
Assert-Result $defaults.UseBroadcast $false 'Broadcast processing is opt-in'
$yield=$type.GetMethod('ShouldYieldToSteam',$flags)
Assert-Result ($yield.Invoke($null,@($true,$false))) $false 'Steam policy does not pause an idle session'
Assert-Result ($yield.Invoke($null,@($true,$true))) $true 'Enabled Steam policy yields during streaming'
Assert-Result ($yield.Invoke($null,@($false,$true))) $false 'Disabled Steam policy does not override user choice'
Assert-Result ($null -eq $assembly.GetType('FortyOne.AudioSwitcher.Mixer')) $true 'Generic routing has no VoiceMeeter launcher or API dependency'
Assert-Result ($null -eq $type.GetMethod('RouteBigscreen',[Reflection.BindingFlags]'Instance,NonPublic')) $true 'Generic routing cannot overwrite Bigscreen preferences'
Assert-Result ($null -eq $settingsType.GetField('AmplifyBigscreen')) $true 'Legacy amplification setting cannot enable app-specific side effects'
$fixture='[{"Enabled":true,"Name":"Virtual Desktop","Condition":"VD connected","Playback":"Speakers (Virtual Desktop Audio)","Microphone":"Microphone (Virtual Desktop Audio)"},{"Enabled":true,"Name":"Pixel Buds","Condition":"Devices available","Playback":"Headphones (Sample Buds Stereo)","Microphone":"Echo Cancelling Speakerphone (Sample USB Speakerphone)"},{"Enabled":true,"Name":"Speakerphone","Condition":"Devices available","Playback":"Echo Cancelling Speakerphone (Sample USB Speakerphone)","Microphone":"Echo Cancelling Speakerphone (Sample USB Speakerphone)"}]'
$listType=$old.Rules.GetType()
$rules=$json.Deserialize($fixture,$listType)
$choose=$type.GetMethod('ChooseRule',$flags)
$devices=New-Object 'System.Collections.Generic.List[System.Collections.Generic.Dictionary[string,string]]'
function Add-Device($name,$deviceName,$direction){
    $row=New-Object 'System.Collections.Generic.Dictionary[string,string]'
    $row.Add('Name',$name);$row.Add('Device Name',$deviceName);$row.Add('Direction',$direction)
    $devices.Add($row)
}
Add-Device 'Speakers' 'Virtual Desktop Audio' 'Render'
Add-Device 'Microphone' 'Virtual Desktop Audio' 'Capture'
Add-Device 'Headphones' "2- Sample Buds Stereo" 'Render'
Add-Device 'Headset' "Sample Buds Hands-Free AG Audio" 'Render'
Add-Device 'Headset' "Sample Buds Hands-Free AG Audio" 'Capture'
Add-Device 'Echo Cancelling Speakerphone' '2- Sample USB Speakerphone' 'Render'
Add-Device 'Echo Cancelling Speakerphone' '2- Sample USB Speakerphone' 'Capture'
$results=New-Object 'System.Collections.Generic.List[string]'
Assert-Result ($choose.Invoke($null,@($rules.PSObject.BaseObject,$devices.PSObject.BaseObject,$false,$results.PSObject.BaseObject))) 1 'Disconnected VD endpoints cannot outrank Buds Stereo with Jabra mic'
Assert-Result $results[0] 'VD disconnected' 'Interface explains why the VD rule was skipped'
$results.Clear()
Assert-Result ($choose.Invoke($null,@($rules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$results.PSObject.BaseObject))) 0 'Connected VD wins by default'
$results.Clear()
$devices.RemoveAt(2)
Assert-Result ($choose.Invoke($null,@($rules.PSObject.BaseObject,$devices.PSObject.BaseObject,$false,$results.PSObject.BaseObject))) 2 'Jabra fallback wins when Buds Stereo is absent'
$results.Clear()
$rules[0].Enabled=$false
Assert-Result ($choose.Invoke($null,@($rules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$results.PSObject.BaseObject))) 2 'Disabled rules are skipped'
$results.Clear()
$rules[2].Microphone='Unavailable microphone'
Assert-Result ($choose.Invoke($null,@($rules.PSObject.BaseObject,$devices.PSObject.BaseObject,$false,$results.PSObject.BaseObject))) -1 'A missing mic prevents a partial device pair'
$rules=$json.Deserialize($fixture,$listType)
$fallback=$rules[2]
$rules.RemoveAt(2)
$rules.Insert(0,$fallback)
$roundTrip=$json.Deserialize($json.Serialize($rules),$rules.GetType())
$results.Clear()
Assert-Result ($choose.Invoke($null,@($roundTrip.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$results.PSObject.BaseObject))) 0 'Saved user priority is honoured'
Assert-Result $roundTrip[0].Name 'Speakerphone' 'Rule order persists through settings serialization'


# Application preferences: selection, independent direction, Steam coexistence and invalid input.
$appType=$assembly.GetType('FortyOne.AudioSwitcher.ApplicationRoutingRule')
$appLogic=$assembly.GetType('FortyOne.AudioSwitcher.ApplicationRouting')
$plan=$appLogic.GetMethod('Plan',$flags)
$appRulesType=[System.Collections.Generic.List``1].MakeGenericType($appType)
$appFixture='[{"Enabled":true,"Name":"Processed mic in VR","Application":"Example.exe","Condition":"VD connected","Direction":"Capture","Device":"Microphone (Virtual Desktop Audio)","DuringSteam":true},{"Enabled":true,"Name":"Output","Application":"Example.exe","Condition":"Devices available","Direction":"Render","Device":"Speakers (Virtual Desktop Audio)","DuringSteam":true}]'
$appRules=$json.Deserialize($appFixture,$appRulesType)
$devices[0]['Item ID']='output-id'
$devices[1]['Item ID']='input-id'
$appResults=New-Object 'System.Collections.Generic.List[string]'
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$false,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 2 'Application input and output have independent winning rules'
Assert-Result $routes[0].Target 'input-id' 'Application mic resolves the selected capture endpoint'
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$false,$false,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 1 'VD disconnect releases conditional app mic but keeps unrelated output'
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$true,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 2 'Unrelated application routes can remain active during Steam streaming'
$appRules[0].DuringSteam=$false
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$true,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 1 'Application rule can explicitly yield during Steam streaming'
$appRules[0].DuringSteam=$true
$appRules[0].Application='streaming_client.exe'
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$true,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 1 'Active Steam client routing cannot be overridden by app rules'
$appRules[0].Application='..\Example.exe'
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$false,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 1 'Executable paths and command-like names are rejected'
$appRules[0].Application='Example.exe'
$appRules.Add($appRules[0])
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$false,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 2 'Only the highest priority app rule per direction wins'
Assert-Result $appResults[2] 'Ready, lower priority' 'Lower priority application rules explain why they do not apply'
$appRules[0].Device='missing'
$appResults.Clear()
$routes=$plan.Invoke($null,@($appRules.PSObject.BaseObject,$devices.PSObject.BaseObject,$true,$false,$appResults.PSObject.BaseObject))
Assert-Result $routes.Count 1 'Unavailable processed microphone cannot claim an application route'
Assert-Result $defaults.PauseForSteam $true 'New installations yield Windows defaults to active Steam streaming'
$appSettings=$json.Deserialize('{"ApplicationRules":'+$appFixture+'}',$settingsType)
Assert-Result ($json.Deserialize($json.Serialize($appSettings),$settingsType).ApplicationRules.Count) 2 'Application routing rules survive a settings reload'
$release=$appLogic.GetMethod('ShouldRelease',$flags)
$routeType=$assembly.GetType('FortyOne.AudioSwitcher.ApplicationRoute')
$previous=[Activator]::CreateInstance($routeType)
$previous.Application='Example.exe';$previous.Direction='Capture';$previous.Target='input-id'
$routeListType=[System.Collections.Generic.List``1].MakeGenericType($routeType)
$emptyRoutes=[Activator]::CreateInstance($routeListType)
$appRules[0].DuringSteam=$true
Assert-Result ($release.Invoke($null,@($previous,$emptyRoutes.PSObject.BaseObject,$appRules.PSObject.BaseObject,$false))) $true 'Disconnect or removed rule releases only a previously owned app preference'
$appRules[0].DuringSteam=$false
Assert-Result ($release.Invoke($null,@($previous,$emptyRoutes.PSObject.BaseObject,$appRules.PSObject.BaseObject,$true))) $false 'Yielding app rule does not reset preferences while Steam owns routing'
$previous.Application='steam.exe'
Assert-Result ($release.Invoke($null,@($previous,$emptyRoutes.PSObject.BaseObject,$appRules.PSObject.BaseObject,$true))) $false 'Ownership cleanup also leaves active Steam applications untouched'
$reloadedOwner=$json.Deserialize($json.Serialize($previous),$routeType)
Assert-Result $reloadedOwner.Key 'steam.exe|Capture' 'Owned app identity survives process restarts for deferred cleanup'
