$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$type=$assembly.GetType('FortyOne.AudioSwitcher.DeviceArtwork')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$kind=$type.GetMethod('Kind',$flags)
function Check($actual,$expected,$label){if($actual -ne $expected){throw "FAILED: $label"};'Passed: '+$label}
Check ($kind.Invoke($null,@('Headphones','Pixel Buds Pro 2 Stereo','',$false))) 'earbuds' 'Stereo earbuds are not generic over-ear headphones'
Check ($kind.Invoke($null,@('Headset','Pixel Buds Pro 2 Hands-Free AG Audio','',$false))) 'earbuds-call' 'Call profile remains visually distinct from stereo'
Check ($kind.Invoke($null,@('Speakerphone','Jabra SPEAK 510','',$false))) 'speakerphone' 'Jabra speakerphone uses its physical form'
Check ($kind.Invoke($null,@('Headset','Jabra Evolve','Headset',$false))) 'headset' 'Other Jabra products are not mislabeled as speakerphones'
Check ($kind.Invoke($null,@('Speakers','Virtual Desktop Audio','',$false))) 'vr' 'VR software endpoints use headset artwork'
Check ($kind.Invoke($null,@('Speakers','NVIDIA Broadcast','',$false))) 'broadcast' 'Broadcast identity takes precedence over generic speakers'
Check ($kind.Invoke($null,@('Microphone','Example','DesktopMicrophone',$true))) 'microphone' 'Unrecognized inputs retain an honest microphone fallback'
Check ($kind.Invoke($null,@('Display','NVIDIA High Definition Audio','Monitor',$false))) 'monitor' 'Display audio uses monitor artwork'
Check ($kind.Invoke($null,@('Digital Output','Realtek','Digital',$false))) 'digital' 'Digital output is represented as a digital connector'
$image=$type.GetMethod('Image',$flags)
$normal=$image.Invoke($null,@('earbuds',32,$false,''))
$call=$image.Invoke($null,@('earbuds-call',32,$false,''))
Check ([object]::ReferenceEquals($normal,$call)) $false 'Device-profile caches cannot share the wrong icon'
Check ([object]::ReferenceEquals($normal,$image.Invoke($null,@('earbuds',32,$false,'')))) $true 'Repeated refreshes reuse bounded artwork cache entries'
$icon=$type.GetMethod('IconFor',$flags).Invoke($null,@('app',$false))
try { Check ($icon.Handle -ne [IntPtr]::Zero) $true 'Tray icon retains its own native handle' } finally { $icon.Dispose() }
