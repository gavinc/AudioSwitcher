$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\FortyOne.AudioSwitcher\bin\Release\net48\AudioSwitcher.exe").Path)
$program=$assembly.GetType('FortyOne.AudioSwitcher.Program')
$temporary=Join-Path $env:TEMP ('AudioSwitcherUiTest-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporary | Out-Null
$program.GetProperty('AppDataDirectory').GetSetMethod($true).Invoke($null,@([string]$temporary))
$tabs=New-Object Windows.Forms.TabControl
[void]$tabs.TabPages.Add('Playback');[void]$tabs.TabPages.Add('Recording')
$controllerType=$assembly.GetType('FortyOne.AudioSwitcher.RoutingController')
$controller=[Activator]::CreateInstance($controllerType,[object[]]@($tabs.PSObject.BaseObject))
$timer=$controllerType.GetField('timer',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($controller)
[void]$timer.Change(-1,-1)
$show=$controllerType.GetMethod('ShowEditor')
function Check($condition,$label) { if(-not $condition){throw "FAILED: $label"};'Passed: '+$label }
try {
 Check ($tabs.TabPages[0].Text -eq 'General routing') 'General routing is explicitly named and first'
 $general=$tabs.TabPages[0]
 $tabs.TabPages.Remove($general)
 $show.Invoke($controller,@($tabs.PSObject.BaseObject))
 Check ($tabs.TabPages[0] -eq $general) 'Missing general page is restored on reopen'
 Check ($tabs.TabPages[1].Text -eq 'Application routing') 'Application routing is restored beside general routing'
 1..3 | ForEach-Object { $show.Invoke($controller,@($tabs.PSObject.BaseObject)) }
 Check ($tabs.TabPages.Count -eq 4) 'Repeated opens do not duplicate or lose routing pages'
 Check ($tabs.SelectedTab -eq $general) 'Reopen selects general routing'
} finally {
 $tabs.Dispose()
 foreach($file in (Get-ChildItem -LiteralPath $temporary -File)){Remove-Item -LiteralPath $file.FullName}
 Remove-Item -LiteralPath $temporary
}
