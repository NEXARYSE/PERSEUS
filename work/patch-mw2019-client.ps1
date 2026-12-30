param(
 [Parameter(Mandatory=$true)][string]$InputPath,
 [Parameter(Mandatory=$true)][string]$ExpectedSha256,
 [Parameter(Mandatory=$true)][string]$CecilPath,
 [string]$OutputPath=(Join-Path $PSScriptRoot 'game-assets/mw2019.CodReloaded.exe')
)
$ErrorActionPreference='Stop'
if((Get-FileHash -LiteralPath $InputPath).Hash -ne $ExpectedSha256){throw 'Unexpected source client hash'}
Add-Type -Path $CecilPath
$source=[Mono.Cecil.ModuleDefinition]::ReadModule($InputPath)
try {
 $type=$source.Types|Where-Object Name -eq 'CodReloaded'
 $ctor=@($type.Methods|Where-Object {$_.IsConstructor -and $_.Parameters.Count -eq 1 -and $_.Parameters[0].ParameterType.FullName -eq 'System.String[]'})
 $show=@($type.Methods|Where-Object {$_.Name -eq 'ShowPage' -and $_.Parameters.Count -eq 1 -and $_.Parameters[0].ParameterType.FullName -eq 'System.Int32'})
 if($ctor.Count -ne 1 -or $show.Count -ne 1){throw 'Unexpected client startup structure'}
 $ctor=$ctor[0];$show=$show[0]
 if($ctor.Body.Instructions|Where-Object {$_.Operand -eq '--mw2019'}){throw 'Client already contains the startup switch'}
 $returns=@($ctor.Body.Instructions|Where-Object {$_.OpCode.Code -eq [Mono.Cecil.Cil.Code]::Ret})
 if($returns.Count -ne 1){throw 'Unexpected constructor return structure'}
 $ret=$returns[0];$il=$ctor.Body.GetILProcessor()
 $array=[Mono.Cecil.TypeReference]::new('System','Array',$source,$source.TypeSystem.CoreLibrary)
 $index=[Mono.Cecil.MethodReference]::new('IndexOf',$source.TypeSystem.Int32,$array)
 $gp=[Mono.Cecil.GenericParameter]::new('T',$index);$index.GenericParameters.Add($gp)
 $index.Parameters.Add([Mono.Cecil.ParameterDefinition]::new([Mono.Cecil.ArrayType]::new($gp)))
 $index.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($gp))
 $generic=[Mono.Cecil.GenericInstanceMethod]::new($index);$generic.GenericArguments.Add($source.TypeSystem.String)
 $ops=@(
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Brfalse,$ret),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr,'--mw2019'),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$generic),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4_0),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Blt,$ret),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4_1),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$show)
 )
 foreach($op in $ops){$il.InsertBefore($ret,$op)}
 # Keep a background native update from discarding this UI-only startup route.
 # Normal launches, manual update controls and update confirmation stay original.
 $shown=@($type.Methods|Where-Object {$_.Name -eq 'OnLauncherShown' -and $_.Parameters.Count -eq 1})
 $report=@($type.Methods|Where-Object {$_.Name -eq 'ReportLauncherVersion' -and $_.Parameters.Count -eq 0})
 if($shown.Count -ne 1 -or $report.Count -ne 1){throw 'Unexpected native update startup structure'}
 $shown=$shown[0];$originalEntry=$shown.Body.Instructions[0];$il=$shown.Body.GetILProcessor()
 $guard=@(
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Brfalse,$originalEntry),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr,'--mw2019'),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$generic),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4_0),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Blt,$originalEntry),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$report[0]),
  [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret)
 )
 foreach($op in $guard){$il.InsertBefore($originalEntry,$op)}
 $source.Write([IO.Path]::GetFullPath($OutputPath))
}finally{$source.Dispose()}
$original=[Mono.Cecil.ModuleDefinition]::ReadModule($InputPath)
$patched=[Mono.Cecil.ModuleDefinition]::ReadModule($OutputPath)
try {
 $a=$original.Types|Where-Object Name -eq 'CodReloaded';$b=$patched.Types|Where-Object Name -eq 'CodReloaded'
 $changed=@(foreach($method in $a.Methods|Where-Object HasBody){
  $other=$b.Methods|Where-Object FullName -eq $method.FullName
  if([string]::Join("`n",@($method.Body.Instructions|ForEach-Object ToString)) -ne [string]::Join("`n",@($other.Body.Instructions|ForEach-Object ToString))){$method.FullName}
 })
 $expected=@('System.Void CodReloaded::.ctor(System.String[])','System.Void CodReloaded::OnLauncherShown(System.String[])')
 if($changed.Count -ne 2 -or @($changed|Where-Object {$_ -notin $expected}).Count){throw 'Unexpected client method changes'}
}finally{$original.Dispose();$patched.Dispose()}
[pscustomobject]@{Size=(Get-Item -LiteralPath $OutputPath).Length;Hash=(Get-FileHash -LiteralPath $OutputPath).Hash;Version=[Diagnostics.FileVersionInfo]::GetVersionInfo($OutputPath).FileVersion}
