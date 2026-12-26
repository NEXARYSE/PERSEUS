$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$root=Join-Path $PSScriptRoot ('test-bo4-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
Add-Type -TypeDefinition @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
public static class BO4ClientCheck {
    public static void Run(Assembly assembly,string root) {
        var flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
        var type=assembly.GetType("BlackOpsIIInstaller",true);
        string revision=(string)type.GetField("ProjectBO4Revision",flags).GetRawConstantValue();
        var entries=(IEnumerable)type.GetMethod("ReadEntries",flags).Invoke(null,new object[]{"bo4",new[]{"project-bo4"}});
        int checkedFiles=0;
        foreach(var entry in entries) {
            var row=entry.GetType();
            string path=(string)row.GetField("Path").GetValue(entry);
            if(path!="project-bo4/internals/T8ShieldSupport/Lua/Frontend/CustomCamos.luacallstackdb" &&
               path!="project-bo4/internals/T8ShieldSupport/Lua/Frontend/CustomCamos.luac") continue;
            var sources=(IEnumerable<string>)type.GetMethod("DownloadSources",flags).Invoke(null,new[]{entry});
            bool pinned=false;
            foreach(string source in sources) if(source.Contains("githubusercontent.com")) {
                if(source.Contains("/main/") || !source.Contains("/"+revision+"/")) throw new Exception("Unpinned BO4 GitHub source.");
                pinned=true;
            }
            if(!pinned) throw new Exception("BO4 fallback missing.");
            if(path.EndsWith(".luacallstackdb") && (long)row.GetField("Size").GetValue(entry)!=158344) throw new Exception("Stale CustomCamos manifest.");
            string target=System.IO.Path.Combine(root,System.IO.Path.GetFileName(path));
            var task=(Task)type.GetMethod("Download",flags).Invoke(null,new object[]{entry,target,new Action<long,int>((a,b)=>{}),CancellationToken.None});
            task.GetAwaiter().GetResult();
            if(!(bool)type.GetMethod("Matches",flags).Invoke(null,new object[]{target,entry,CancellationToken.None})) throw new Exception("Downloaded BO4 file failed integrity.");
            checkedFiles++;
        }
        if(checkedFiles!=2) throw new Exception("BO4 test entries missing.");
    }
}
'@
[BO4ClientCheck]::Run($assembly,[string]$root)
Write-Output 'PASS: both CustomCamos files download through the actual installer and match manifest sizes/checksums; GitHub fallback URLs pin the manifest revision. No client or game executable was run.'
