$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$t=$asm.GetType('FortyOne.AudioSwitcher.BroadcastConnector')
$normalize=$t.GetMethod('NormalizeLabel',$flags)
$unique=$t.GetMethod('UniqueSourceIndex',$flags)
function Check($actual,$expected,$label){if($actual -ne $expected){throw "FAILED: $label"};'Passed: '+$label}
Check ($normalize.Invoke($null,@('  Microphone (2- Example USB)  '))) 'MICROPHONE (EXAMPLE USB)' 'Source labels normalize whitespace and endpoint numbering'
$labels=[string[]]@('Microphone (2- Example USB)','Microphone (Virtual Device)')
Check ($unique.Invoke($null,@($labels,'Microphone (Example USB)'))) 0 'Unique physical microphone match resolves correctly'
Check ($unique.Invoke($null,@($labels,'Microphone (Virtual Device)'))) 1 'Virtual microphone is not confused with physical fallback'
Check ($unique.Invoke($null,@($labels,'Microphone (Missing)'))) -1 'Missing source cannot silently select another microphone'
$duplicates=[string[]]@('Microphone (2- Example USB)','Microphone (Example USB)')
Check ($unique.Invoke($null,@($duplicates,'Microphone (Example USB)'))) -1 'Ambiguous normalized source names fail safely'
Check ($unique.Invoke($null,@($labels,''))) -1 'Empty source is rejected'
$retryType=$asm.GetType('FortyOne.AudioSwitcher.SourceSelectionRetry')
$retry=[Activator]::CreateInstance($retryType,$true)
$instance=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$needs=$retryType.GetMethod('NeedsAttempt',$instance);$record=$retryType.GetMethod('Record',$instance);$clear=$retryType.GetMethod('Clear',$instance)
$now=[DateTime]::UtcNow
Check ($needs.Invoke($retry,@('source-a',$now))) $true 'A new source attempts synchronization immediately'
$record.Invoke($retry,@('source-a',$now,$false))
Check ($needs.Invoke($retry,@('source-a',$now.AddSeconds(5)))) $false 'Failed synchronization waits for bounded retry delay'
Check ($needs.Invoke($retry,@('source-a',$now.AddSeconds(10)))) $true 'Failed synchronization retries without another device transition'
Check ($needs.Invoke($retry,@('source-b',$now.AddSeconds(1)))) $true 'Fallback or headset rule change bypasses the old failure delay'
$record.Invoke($retry,@('source-a',$now,$true))
Check ($needs.Invoke($retry,@('source-a',$now.AddSeconds(1)))) $true 'Readback drift after success can be repaired immediately'
$clear.Invoke($retry,@())
Check ($needs.Invoke($retry,@('source-a',$now))) $true 'Resume clears stale retry state'
