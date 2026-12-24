param([Parameter(Mandatory=$true)][string]$ClientPath,
    [Parameter(Mandatory=$true)][string]$MoonSharpPath)
$ErrorActionPreference='Stop'
function Assert($condition,$message) {if(!$condition){throw $message}}
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$method=$assembly.GetType('BlackOpsIIInstaller').GetMethod('ApplyHorizonClientSettings',[Reflection.BindingFlags]'Static,NonPublic')
$root=Join-Path $env:TEMP ('perseus-hmw-policy-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$target=Join-Path $root 'hmw-mod.exe'
Copy-Item -LiteralPath $ClientPath -Destination $target
$original=[IO.File]::ReadAllBytes($target)
$originalHash=(Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
Assert ($originalHash -eq '940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8') 'Fixture is not the supported distributed client'
$profile=Join-Path $root 'players2'
[IO.Directory]::CreateDirectory($profile)|Out-Null
[IO.File]::WriteAllText((Join-Path $profile 'progress.json'),'{"experience":123456,"prestige":2}')
$method.Invoke($null,[object[]]@([string]$root))|Out-Null
$patched=[IO.File]::ReadAllBytes($target)
$patchedHash=(Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
Assert ($patchedHash -eq 'C38409F82F073437CDA4EE4210B717DF8335154F829E07AFDF0C14E90F9B42D9') 'Unexpected policy output'
Assert ($patched.Length -eq $original.Length) 'PE layout changed'
$offset=11382996;$capacity=1603
# Hash the unaffected prefix/suffix instead of checking only a matching total size.
$sha=[Security.Cryptography.SHA256]::Create()
Assert ([Convert]::ToBase64String($sha.ComputeHash($original,0,$offset)) -eq [Convert]::ToBase64String($sha.ComputeHash($patched,0,$offset))) 'Bytes before Lua resource changed'
Assert ([Convert]::ToBase64String($sha.ComputeHash($original,$offset+$capacity,$original.Length-$offset-$capacity)) -eq [Convert]::ToBase64String($sha.ComputeHash($patched,$offset+$capacity,$patched.Length-$offset-$capacity))) 'Bytes after Lua resource changed'
$sha.Dispose()
Assert ((Get-FileHash ($target+'.perseus-unlocks-original') -Algorithm SHA256).Hash -eq $originalHash) 'Original client backup is invalid'
$method.Invoke($null,[object[]]@([string]$root))|Out-Null
Assert ((Get-FileHash $target -Algorithm SHA256).Hash -eq $patchedHash) 'Second application changed the client'
Assert ((Get-Content (Join-Path $profile 'progress.json') -Raw) -ceq '{"experience":123456,"prestige":2}') 'Player progression was changed'
# Simulate a verification/repair restoring the provider's original file.
Copy-Item -LiteralPath $ClientPath -Destination $target -Force
$method.Invoke($null,[object[]]@([string]$root))|Out-Null
Assert ((Get-FileHash $target -Algorithm SHA256).Hash -eq $patchedHash) 'Repair did not reapply the policy'
$bad=Join-Path $root 'unknown'
[IO.Directory]::CreateDirectory($bad)|Out-Null
$badFile=Join-Path $bad 'hmw-mod.exe'
[IO.File]::WriteAllText($badFile,'unsupported runtime')
$refused=$false
try {$method.Invoke($null,[object[]]@([string]$bad))|Out-Null} catch {$refused=$true}
Assert $refused 'Unknown runtime accepted'
Assert ((Get-Content $badFile -Raw) -ceq 'unsupported runtime') 'Unknown runtime was modified'
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath))|Out-Null
$replacement=[Text.Encoding]::ASCII.GetString($patched,$offset,$capacity)
$harness=@'
local saved={ui_unlockall=true,cg_unlockall_items=true,cg_unlockall_loot=true,cg_unlockall_classes=true}
local stock={enabled=true,experience=123456,prestige=2}
function stock:setunlockall(value) self.enabled=value end
function stock:getunlockall() return self.enabled end
function stock:getlevel() return 24 end
playerstats=stock
Engine={SetDvarBool=function(k,v) saved[k]=v end,ToUpperCase=function(s) return s end,Localize=function(s) return s end}
local builder
local controls=0
local levelcontrols=0
function createdivider(_,label) assert(label=='Level Options') end
function prestigeeditbutton(_,callback) assert(type(callback)=='function');levelcontrols=levelcontrols+1 end
function rankeditbutton(_,callback) assert(type(callback)=='function');levelcontrols=levelcontrols+1 end
LUI={MenuBuilder={registerType=function(name,fn) assert(name=='stats_menu');builder=fn end},
 MenuTemplate={new=function() return {AddBackButton=function() controls=controls+1 end} end},
 Options={InitScrollingList=function() end,AddOptionTextInfo=function() end,
  CreateOptionButton=function() error('Unlock option was created') end},
 FlowManager={RequestAddMenu=function(...) return 'opened' end}}
luiglobals={GenericMenuDims={OptionMenuWidth=400}}
'@
$checks=@'
assert(stock.enabled==false)
assert(stock.experience==123456 and stock.prestige==2)
for _,name in ipairs({'ui_unlockall','cg_unlockall_items','cg_unlockall_loot','cg_unlockall_classes'}) do
 assert(saved[name]==false)
 Engine.SetDvarBool(name:upper(),true)
 assert(saved[name:upper()]==false)
end
playerstats:setunlockall(true)
assert(stock.enabled==false and playerstats:getunlockall()==false)
assert(playerstats:getlevel()==24)
Engine.SetDvarBool('unrelated_setting',true)
assert(saved.unrelated_setting==true)
assert(builder({}) and controls==1 and levelcontrols==2)
stock.enabled=true
assert(LUI.FlowManager.RequestAddMenu(nil,'other_menu')=='opened')
assert(stock.enabled==false)
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$replacement+"`n"+$checks)
Write-Output 'PASS: pinned runtime, Lua-only byte changes, exact original backup, repeat launch, repair/reapply, unsupported version rejected unchanged, earned profile retained, Lua unlock setter blocked, flags off, unlock control removed, other settings and level controls retained'
Write-Output ('Fixtures: '+$root)
