$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$root=Join-Path $PSScriptRoot ('test-cod-prelaunch-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
Add-Type -ReferencedAssemblies System.Core -TypeDefinition @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
public static class CodPrelaunchCheck {
    static BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static object Call(Type type,string name,params object[] args) { return type.GetMethod(name,flags).Invoke(null,args); }
    public static void Run(Assembly assembly,string root) {
        var launcher=assembly.GetType("Launcher",true);
        foreach(string id in new[]{"cod1","coduo","cod2","cod4","mw2","ghosts","aw","bo3","iw","mwr","bo4"}) {
            string args=(string)Call(launcher,"CodPlayerArguments",id,"client.exe","-flag","Test Player");
            if(!args.Contains("\"Test Player\"") || !args.Contains(id=="bo3" || id=="bo4" ? "-name" : "+set name")) throw new Exception("Missing name: "+id);
        }
        if((string)Call(launcher,"CodPlayerArguments","bo2","plutonium.exe","original","Test")!="original") throw new Exception("Plutonium account name must be retained.");
        string safe=(string)Call(launcher,"CodPlayerArguments","bo4","client.exe","-online","a\";\r\n\\b");
        if(safe!="-online -name \"ab\"") throw new Exception("Unsafe name escaping: "+safe);
        var catalog=(IEnumerable)launcher.GetField("LauncherCatalog",flags).GetValue(null);
        foreach(var game in catalog) {
            string id=(string)game.GetType().GetField("Id").GetValue(game);
            if(!(bool)Call(launcher,"ManagedCod",game)) continue;
            string[] variants=(string[])Call(launcher,"CodExecutableVariants",game);
            if(id=="bo4" && !variants.Contains("BlackOps4_boot.exe")) throw new Exception("BO4 alias missing.");
            if(id=="mw2r" && !variants.Contains("MW2 Campaign Remastered Launcher.exe")) throw new Exception("MW2R alias missing.");
            if(!((string)Call(launcher,"CodPrerequisites",id)).Contains("DirectX June 2010")) throw new Exception("Prerequisites missing.");
        }
        var installer=assembly.GetType("BlackOpsIIInstaller",true);
        string revision=null;
        string[] clients={"cod1","coduo","cod2x","iw3x","iw3sp-mod","alt-launchers","iw4x","t6","iw6x","s1x","boiii","iw7-mod","h1-mod","h2-mod","project-bo4"};
        var fetch=(Task<Dictionary<string,object>>)Call(installer,"CurrentClientManifests",clients,CancellationToken.None,new Action<string>(value=>revision=value));
        var manifests=fetch.GetAwaiter().GetResult();
        if(manifests.Count!=clients.Length || revision==null) throw new Exception("Missing current manifests.");
        Console.WriteLine("PASS: current immutable manifests for all "+clients.Length+" clients at "+revision);
        var entries=(IEnumerable)Call(installer,"ReadClientEntries","bo4",new[]{"project-bo4"},manifests,revision);
        object fixture=null;
        foreach(var entry in entries) {
            var type=entry.GetType();
            if(!(bool)type.GetField("ClientFile").GetValue(entry)) continue;
            var sources=(IEnumerable<string>)Call(installer,"DownloadSources",entry);
            if(sources.Any(source=>!source.Contains("/"+revision+"/"))) throw new Exception("Unpinned payload.");
            if(((string)type.GetField("Path").GetValue(entry)).EndsWith("CustomCamos.luac")) fixture=entry;
        }
        if(fixture==null) throw new Exception("Repair fixture missing.");
        var entryType=fixture.GetType();
        entryType.GetField("Destination").SetValue(fixture,"fixture.luac");
        var files=Array.CreateInstance(entryType,1);files.SetValue(fixture,0);
        string target=Path.Combine(root,"fixture.luac");
        for(int pass=0;pass<3;pass++) {
            if(pass==1) File.WriteAllText(target,"corrupted");
            ((Task)Call(installer,"InstallFiles",root,files,null,CancellationToken.None,true)).GetAwaiter().GetResult();
            if(!(bool)Call(installer,"Matches",target,fixture,CancellationToken.None)) throw new Exception("Repair failed.");
        }
        if(File.ReadAllText(target+".perseus-original")!="corrupted") throw new Exception("Repair did not preserve old file.");
        var stamp=File.GetLastWriteTimeUtc(target);
        ((Task)Call(installer,"InstallFiles",root,files,null,CancellationToken.None,true)).GetAwaiter().GetResult();
        if(File.GetLastWriteTimeUtc(target)!=stamp) throw new Exception("Valid file unnecessarily replaced.");
        using(var cancel=new CancellationTokenSource()) {
            cancel.Cancel();
            try { ((Task)Call(installer,"VerifyCurrentClients",root,"bo4",new[]{"project-bo4"},null,cancel.Token)).GetAwaiter().GetResult();throw new Exception("Cancellation ignored."); }
            catch(OperationCanceledException) {}
        }
        Console.WriteLine("PASS: names, aliases, prerequisites, immutable payloads, missing/corrupt repair, backup, unchanged files and cancellation. No game executable ran.");
    }
}
'@
[CodPrelaunchCheck]::Run($assembly,$root)
