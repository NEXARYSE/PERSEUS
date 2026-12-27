$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$a=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$t=$a.GetType('ContentPanel',$true)
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$viewport=[Activator]::CreateInstance($t,[object[]]@($false,$true,$false,$false))
try {
 $viewport.Size=[Drawing.Size]::new(800,500)
 $content=[Windows.Forms.Panel]::new();$content.Size=[Drawing.Size]::new(800,2000)
 $t.GetMethod('SetContent',$flags).Invoke($viewport,[object[]]@($content))|Out-Null
 $scroll=$t.GetMethod('ScrollTo',$flags);$wheel=$t.GetMethod('ScrollWheel',$flags);$tick=$t.GetMethod('AdvanceWheel',$flags)
 $offset=$t.GetProperty('ScrollOffset',$flags)
 if([Windows.Forms.SystemInformation]::MouseWheelScrollLines -ne 0){
  $scroll.Invoke($viewport,[object[]]@(400))|Out-Null
  $wheel.Invoke($viewport,[object[]]@(-120))|Out-Null
  $down=[int]$offset.GetValue($viewport,$null)
  if($down -le 400){throw 'Wheel input waited for a timer before moving'}
  $wheel.Invoke($viewport,[object[]]@(120))|Out-Null
  if([int]$offset.GetValue($viewport,$null) -ge $down){throw 'Reverse wheel input retained the old directional backlog'}
  1..20|ForEach-Object {$tick.Invoke($viewport,@())|Out-Null}
  $value=[int]$offset.GetValue($viewport,$null)
  if($value -lt 0 -or $value -gt 1500){throw 'Scroll escaped viewport bounds'}
 }
 $scroll.Invoke($viewport,[object[]]@(99999))|Out-Null
 if([int]$offset.GetValue($viewport,$null) -ne 1500){throw 'End clamp failed'}
 $scroll.Invoke($viewport,[object[]]@(-10))|Out-Null
 if([int]$offset.GetValue($viewport,$null) -ne 0){throw 'Home clamp failed'}
 Write-Output 'PASS: immediate wheel response, immediate direction reversal, and scroll bounds.'
}finally{$viewport.Dispose()}
