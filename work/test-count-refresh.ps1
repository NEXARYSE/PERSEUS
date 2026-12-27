$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$static=[Reflection.BindingFlags]'Static,NonPublic,Public'
$instance=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$root=Join-Path $PSScriptRoot ('test-count-refresh-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$folder=$type.GetField('Folder',$static);$state=$type.GetField('State',$static)
$oldFolder=$folder.GetValue($null);$oldState=$state.GetValue($null)
$folder.SetValue($null,$root);$state.SetValue($null,(Join-Path $root 'launcher.xml'))
$launcher=$null;$card=$null
try {
 $launcher=$type.GetConstructor($instance,$null,[type[]]@([bool]),$null).Invoke([object[]]@($false))
 $game=$type.GetField('LauncherCatalog',$static).GetValue($null)|Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq 'xdefiant'}
 $card=New-Object Windows.Forms.Panel
 $type.GetMethod('AddPlayerBadges',$instance).Invoke($launcher,[object[]]@($card.PSObject.BaseObject,$game.PSObject.BaseObject))|Out-Null
 $badge=$card.Controls[0]
 $apply=$type.GetMethod('ApplyBattleCatCounts',$instance)
 $update=$type.GetMethod('UpdateBattleCatBadge',$instance)
 $args=New-Object object[] 2
 $args[0]=[Nullable[long][]]@(23,$null);$args[1]=[DateTimeOffset]::UtcNow
 $apply.Invoke($launcher,$args)|Out-Null
 $update.Invoke($launcher,[object[]]@($card.PSObject.BaseObject))|Out-Null
 if($badge.AccessibleName -notmatch '23' -or $badge.AccessibleName -notmatch 'partial live'){throw 'Reporting host count disappeared when the other host omitted its count'}
 if($badge.GetType().GetField('Stale',$instance).GetValue($badge)){throw 'Fresh reporting count was painted stale'}
 $args[0]=[Nullable[long][]]@($null,$null)
 $apply.Invoke($launcher,$args)|Out-Null
 $update.Invoke($launcher,[object[]]@($card.PSObject.BaseObject))|Out-Null
 if($badge.AccessibleName -notmatch '23\*' -or $badge.AccessibleName -notmatch 'last verified'){throw 'Missing feed erased the last verified partial count or presented it live'}
 $args[0]=[Nullable[long][]]@(0,0)
 $apply.Invoke($launcher,$args)|Out-Null
 $update.Invoke($launcher,[object[]]@($card.PSObject.BaseObject))|Out-Null
 if($badge.AccessibleName -notmatch ' 0$'){throw 'Genuine live zero was not preserved'}
 $type.GetField('BattleCatPlayers',$instance).SetValue($launcher,$null)
 $type.GetField('BattleCatCacheLoaded',$instance).SetValue($launcher,$false)
 $source=$type.GetField('BattleCatCountSource',$static).GetRawConstantValue()
 [IO.File]::WriteAllText((Join-Path $root 'battlecat-count.json'),(@{source=$source;count=41;partial=$true;checkedAt=[DateTimeOffset]::UtcNow.ToString('O')}|ConvertTo-Json))
 $type.GetMethod('LoadBattleCatCount',$instance).Invoke($launcher,@())|Out-Null
 if(!$type.GetField('BattleCatCachedPartial',$instance).GetValue($launcher) -or $type.GetField('BattleCatPlayers',$instance).GetValue($launcher) -ne 41){throw 'Partial cache was not restored'}
 $type.GetField('FetchingPublicCounts',$instance).SetValue($launcher,$true)
 $type.GetMethod('PollBattleCatPlayers',$instance).Invoke($launcher,@())|Out-Null
 $deadline=[DateTime]::UtcNow.AddSeconds(15)
 while($type.GetField('FetchingBattleCatCount',$instance).GetValue($launcher)) {
  if([DateTime]::UtcNow -gt $deadline){throw 'Independent BattleCat refresh did not finish'}
  [Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 20
 }
 if($type.GetField('LastBattleCatPoll',$instance).GetValue($launcher) -eq [DateTime]::MinValue){throw 'Other feeds blocked BattleCat refresh'}
 Write-Output 'PASS: live partial count, genuine zero, retained stale count, partial-cache reload and independent refresh while other feeds are busy. Test settings were isolated.'
}finally {
 if($card){$card.Dispose()};if($launcher){$launcher.Dispose()}
 $folder.SetValue($null,$oldFolder);$state.SetValue($null,$oldState)
}
