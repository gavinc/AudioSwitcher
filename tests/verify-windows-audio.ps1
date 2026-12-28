param([switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$policyType=$assembly.GetType('FortyOne.AudioSwitcher.ApplicationAudioPolicy')
$adapterType=$assembly.GetType('FortyOne.AudioSwitcher.WindowsAudioAdapter')
$pack=$policyType.GetMethod('Pack',$static)
$unpack=$policyType.GetMethod('Unpack',$static)
function Assert-Equal($actual,$expected,$label) { if($actual -ne $expected){throw "FAILED: $label (actual $actual expected $expected)"}; "Passed: $label" }
function Assert-Throws($method,$arguments,$label) { $failed=$false; try { [void]$method.Invoke($null,$arguments) } catch { $failed=$true }; Assert-Equal $failed $true $label }
$render='{0.0.0.00000000}.{11111111-2222-3333-4444-555555555555}'
$capture='{0.0.1.00000000}.{11111111-2222-3333-4444-555555555555}'
Assert-Equal ($unpack.Invoke($null,@($pack.Invoke($null,@($render,0))))) $render 'Render endpoint interface identity round trips'
Assert-Equal ($unpack.Invoke($null,@($pack.Invoke($null,@($capture,1))))) $capture 'Capture endpoint interface identity round trips'
Assert-Equal ($pack.Invoke($null,@($null,0))) $null 'Null target clears only the selected application direction'
Assert-Throws $pack @($render,1) 'Mismatched endpoint direction is rejected before a Windows call'
Assert-Throws $pack @('arbitrary endpoint',0) 'Malformed endpoint identity is rejected before a Windows call'
Assert-Throws $pack @($render,2) 'Invalid audio flow is rejected before a Windows call'
$flow=$adapterType.GetMethod('Flow',$static)
Assert-Equal ($flow.Invoke($null,@('Render'))) 0 'Windows render direction uses enum value zero'
Assert-Equal ($flow.Invoke($null,@('Capture'))) 1 'Windows capture direction uses enum value one'
Assert-Throws $flow @('Anything') 'Unknown direction is rejected'
$name=$adapterType.GetMethod('EndpointName',$static)
Assert-Equal ($name.Invoke($null,@('Microphone (Example USB)','Example USB','Microphone'))) 'Microphone' 'Existing device labels preserve the endpoint name'
Assert-Equal ($name.Invoke($null,@('My custom mic','Example USB','Microphone'))) 'My custom mic' 'Custom endpoint names are preserved'
Assert-Equal ([Runtime.InteropServices.Marshal]::SizeOf([type]$assembly.GetType('FortyOne.AudioSwitcher.WindowsAudio.PropertyValue'))) 24 'x64 property variant has the Windows SDK size'
if(-not $Live) { return }

$adapter=[Activator]::CreateInstance($adapterType,$true)
$read=$adapterType.GetMethod('ReadDevices')
$devices=$read.Invoke($adapter,@())
Assert-Equal ($devices.Count -gt 0) $true 'Native endpoint enumeration works without an external utility'
Assert-Equal (@($devices | Where-Object { -not $_['Item ID'] -or -not $_['Name'] -or -not $_['Device Name'] }).Count) 0 'Enumerated devices have stable IDs and display names'
$getDefault=$adapterType.GetMethod('GetDefault',$instance)
$setDefault=$adapterType.GetMethod('SetDefaultRole',$instance)
$getApp=$adapterType.GetMethod('GetApplication',$instance)
$setApp=$adapterType.GetMethod('SetApplicationRole',$instance)
$defaults=@{}
for($f=0;$f -lt 2;$f++){for($role=0;$role -lt 3;$role++){$defaults["$f|$role"]=$getDefault.Invoke($adapter,@($f,$role))}}
$probePath=Join-Path $env:TEMP ('AudioSwitcherProbe'+[Guid]::NewGuid().ToString('N')+'.exe')
# Silent PCM creates a real app audio identity. It emits no tones and captures no microphone.
$probeCode=@'
public static class AudioSwitcherProbe {
 public static void Main(){
  var stream=new System.IO.MemoryStream(); var writer=new System.IO.BinaryWriter(stream);
  writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(16036);
  writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
  writer.Write((short)1);writer.Write((short)1);writer.Write(8000);writer.Write(16000);
  writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
  writer.Write(16000);writer.Write(new byte[16000]);writer.Flush();stream.Position=0;
  new System.Media.SoundPlayer(stream).PlayLooping();System.Threading.Thread.Sleep(120000);
 }
}
'@
Add-Type -TypeDefinition $probeCode -OutputAssembly $probePath -OutputType ConsoleApplication
$probe=Start-Process -FilePath $probePath -WindowStyle Hidden -PassThru
$originalApp=@{}
$cleanupFailures=New-Object 'System.Collections.Generic.List[string]'
try {
 Start-Sleep -Milliseconds 900
 for($f=0;$f -lt 2;$f++){
  for($role=0;$role -lt 3;$role++){
   $key="$f|$role"
   $originalApp[$key]=$getApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role))
   $endpoint=$defaults[$key]
   if(-not $endpoint){throw "Live test needs a default endpoint for flow $f role $role"}
   $setApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role,[string]$endpoint))
   Assert-Equal ($getApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role))) $endpoint "Native app preference read/write flow $f role $role"
   $setApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role,$null))
   Assert-Equal ($getApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role))) $null "Native app preference reset flow $f role $role"
   # Exercise default setter without switching away from the user's current device.
   $setDefault.Invoke($adapter,@([string]$endpoint,$role))
   Assert-Equal ($getDefault.Invoke($adapter,@($f,$role))) $endpoint "Native default setter preserves flow $f role $role"
  }
 }
 # Preferences are persisted by application identity, not just by the current PID.
 for($f=0;$f -lt 2;$f++){for($role=0;$role -lt 3;$role++){
  $setApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role,[string]$defaults["$f|$role"]))
 }}
 Stop-Process -Id $probe.Id
 $probe.WaitForExit()
 $probe=Start-Process -FilePath $probePath -WindowStyle Hidden -PassThru
 Start-Sleep -Milliseconds 900
 for($f=0;$f -lt 2;$f++){for($role=0;$role -lt 3;$role++){
  Assert-Equal ($getApp.Invoke($adapter,@([uint32]$probe.Id,$f,$role))) $defaults["$f|$role"] "App preference survives process restart flow $f role $role"
 }}
 $setApplication=$adapterType.GetMethod('SetApplication')
 $application=[IO.Path]::GetFileName($probePath)
 Assert-Equal ($setApplication.Invoke($adapter,@($application,'Render',[string]$defaults['0|0']))) $true 'Application-name adapter applies all output roles'
 Assert-Equal ($setApplication.Invoke($adapter,@($application,'Capture',[string]$defaults['1|0']))) $true 'Application-name adapter applies all microphone roles'
 Assert-Equal ($setApplication.Invoke($adapter,@($application,'Render',$null))) $true 'Application-name adapter resets output preferences'
 Assert-Equal ($setApplication.Invoke($adapter,@($application,'Capture',$null))) $true 'Application-name adapter resets microphone preferences'
} finally {
 foreach($key in $originalApp.Keys){
  $parts=$key.Split('|'); try { $setApp.Invoke($adapter,@([uint32]$probe.Id,[int]$parts[0],[int]$parts[1],$originalApp[$key])) } catch { $cleanupFailures.Add($_.ToString()) }
 }
 foreach($key in $defaults.Keys){
  $parts=$key.Split('|'); try {
   $current=$getDefault.Invoke($adapter,@([int]$parts[0],[int]$parts[1]))
   if($current -ne $defaults[$key]){ $setDefault.Invoke($adapter,@([string]$defaults[$key],[int]$parts[1])) }
  } catch { $cleanupFailures.Add($_.ToString()) }
 }
 if(-not $probe.HasExited){ Stop-Process -Id $probe.Id; $probe.WaitForExit() }
 Remove-Item -LiteralPath $probePath -ErrorAction SilentlyContinue
 if($cleanupFailures.Count){throw ('Live test cleanup failed: '+($cleanupFailures -join '; '))}
}
for($f=0;$f -lt 2;$f++){for($role=0;$role -lt 3;$role++){
 Assert-Equal ($getDefault.Invoke($adapter,@($f,$role))) $defaults["$f|$role"] "Original Windows default retained flow $f role $role"
}}
