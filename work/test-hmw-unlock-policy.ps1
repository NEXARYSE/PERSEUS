param([Parameter(Mandatory=$true)][string]$OriginalClientPath,[Parameter(Mandatory=$true)][string]$MoonSharpPath)
$ErrorActionPreference='Stop'
function Assert($value,$message) {if(!$value){throw $message}}
$originalHash='940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8'
$policyHash='6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A'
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
local statWrites=0
playerstats={setunlockall=function(_,v) enabled=v end,getunlockall=function() return enabled end,
 setlevel=function() statWrites=statWrites+1 end,setprestige=function() statWrites=statWrites+1 end}
Engine={SetDvarBool=function(k,v) dvars[k]=v end,Localize=function(t) return t=='@LUA_MENU_STATS' and 'STATS' or t end}
local function button(self,text)
 local b={text=text,disabled=false}
 b.processEvent=function(_,event) if event.name=='disable' then b.disabled=true end end
 return b
end
local template={AddButton=button,new=function() return {AddBackButton=function() end} end}
LUI={MenuTemplate=template,MPLobbyBase={AddPersonalizationButton=function(m) return m:AddButton('@LUA_MENU_STATS') end},
 MenuBuilder={registerType=function(k,f) registered[k]=f end},
 FlowManager={RequestAddMenu=function(_,name) return name end,RequestPopupMenu=function(_,name) return name end}}
'@
$checks=@'
assert(not enabled and playerstats:getunlockall()==false)
playerstats:setunlockall(true)
Engine.SetDvarBool('ui_unlockall',true)
assert(not enabled and dvars.ui_unlockall==false)
playerstats:setlevel(55); playerstats:setprestige(10)
assert(statWrites==0)
assert(LUI.MenuTemplate:AddButton('@LUA_MENU_STATS').disabled)
assert(LUI.MenuTemplate:AddButton('STATS').disabled)
assert(not LUI.MenuTemplate:AddButton('CALLING CARDS').disabled)
local menu={AddButton=button}
assert(LUI.MPLobbyBase.AddPersonalizationButton(menu).disabled)
assert(type(registered.stats_menu)=='function' and registered.stats_menu({})~=nil)
for _,name in ipairs({'RequestAddMenu','RequestPopupMenu'}) do
 assert(LUI.FlowManager[name](nil,'personalization_menu')=='personalization_menu')
 assert(LUI.FlowManager[name](nil,'stats_menu')==nil)
end
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$checks)
Write-Output 'PASS: exact supported HMW policy, repeat application, original backup/profile preservation, Unlock All disabled, Stats button disabled, editor routes blocked, level/prestige setters blocked, Personalization retained; no native game executed'
