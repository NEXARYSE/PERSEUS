param([Parameter(Mandatory=$true)][string]$OriginalClientPath,[Parameter(Mandatory=$true)][string]$MoonSharpPath)
$ErrorActionPreference='Stop'
function Assert($value,$message) {if(!$value){throw $message}}
$originalHash='940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8'
$policyHash='C38409F82F073437CDA4EE4210B717DF8335154F829E07AFDF0C14E90F9B42D9'
Assert ((Get-FileHash $OriginalClientPath).Hash -eq $originalHash) 'Supported original client required'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$apply=$assembly.GetType('BlackOpsIIInstaller').GetMethod('ApplyHorizonClientSettings',[Reflection.BindingFlags]'Static,NonPublic')
$root=Join-Path $env:TEMP ('perseus-hmw-policy-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root|Out-Null
$target=Join-Path $root 'hmw-mod.exe'
Copy-Item -LiteralPath $OriginalClientPath -Destination $target
New-Item -ItemType Directory -Path (Join-Path $root 'players2')|Out-Null
$profile=Join-Path $root 'players2/progress.json'
[IO.File]::WriteAllText($profile,'{"experience":12345,"prestige":2}')
foreach($run in 1,2) {
 $apply.Invoke($null,[object[]]@([string]$root))|Out-Null
 Assert ((Get-FileHash $target).Hash -eq $policyHash) 'Unlock restriction does not match tested policy'
 Assert ((Get-FileHash ($target+'.perseus-unlocks-original')).Hash -eq $originalHash) 'Original backup changed'
 Assert ((Get-Content $profile -Raw) -eq '{"experience":12345,"prestige":2}') 'Profile changed'
}
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath))|Out-Null
$lua=Get-Content 'work/game-assets/hmw-no-unlockall.lua' -Raw
$harness=@'
local dvars,registered={},{}
local enabled=true
playerstats={setunlockall=function(_,v) enabled=v end,getunlockall=function() return enabled end}
Engine={SetDvarBool=function(k,v) dvars[k]=v end}
LUI={MenuBuilder={registerType=function(k,f) registered[k]=f end},FlowManager={RequestAddMenu=function(name) return name end}}
'@
$checks=@'
assert(not enabled and playerstats:getunlockall()==false)
playerstats:setunlockall(true)
Engine.SetDvarBool('ui_unlockall',true)
assert(not enabled and dvars.ui_unlockall==false)
assert(type(registered.stats_menu)=='function') -- Stats and personalization not blocked
assert(LUI.FlowManager.RequestAddMenu('personalization_menu')=='personalization_menu')
assert(LUI.FlowManager.RequestAddMenu('stats_menu')=='stats_menu')
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$checks)
Write-Output 'PASS: exact supported HMW policy, repeat application, original backup/profile preservation, Unlock All disabled, Personalization/Stats routes retained; no native game executed'
