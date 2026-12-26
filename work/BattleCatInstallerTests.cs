using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

// Progress contract stub: compile the unchanged production installer without the game downloader.
sealed class BlackOpsIIInstaller {
    internal sealed class InstallProgress {
        internal readonly long ReadyBytes,TotalBytes,NetworkBytes;
        internal readonly string Path;
        internal readonly double? Fraction;
        internal InstallProgress(long ready,long total,long network,int files,int count,string path,double? fraction=null) { ReadyBytes=ready; TotalBytes=total; NetworkBytes=network; Path=path; Fraction=fraction; }
    }
}
static class BattleCatInstallerTests {
    static int checks;
    static void Check(bool value,string name) { if(!value) throw new Exception(name); checks++; }
    static string Fixture(string parent) {
        string root=Path.Combine(parent,Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root,"XDefiant.exe"),"game fixture, never executed");
        File.WriteAllText(Path.Combine(root,"version.txt"),"main_D6126914_C6126671_S6126854_1963_S3_1_CM5\r\n");
        File.WriteAllText(Path.Combine(root,"player-save.txt"),"existing progression"); return root;
    }
    static void Reject(Action action,string name) {
        try { action(); } catch(IOException) { checks++; return; }
        catch(InvalidDataException) { checks++; return; }
        catch(OperationCanceledException) { checks++; return; }
        throw new Exception("Accepted " + name);
    }
    sealed class CancelAfterWrite : IProgress<BlackOpsIIInstaller.InstallProgress> {
        internal CancellationTokenSource Token;
        public void Report(BlackOpsIIInstaller.InstallProgress progress) { Token.Cancel(); }
    }
    static int Main(string[] args) {
        try {
            string zip=args[0], parent=args[1]; Directory.CreateDirectory(parent);
            BattleCatInstaller.VerifyPackage(zip); checks++;
            string root=Fixture(parent);
            Check(!BattleCatInstaller.Ready(root),"base game alone is not ready");
            string ini=Path.Combine(root,"BattlEye","BELauncher.ini"); Directory.CreateDirectory(Path.GetDirectoryName(ini)); File.WriteAllText(ini,"original");
            BattleCatInstaller.InstallPackage(root,zip,null,CancellationToken.None);
            Check(BattleCatInstaller.Ready(root),"installed readiness");
            Check(File.ReadAllText(Path.Combine(root,"XDefiant.exe"))=="game fixture, never executed","base executable preserved");
            Check(File.ReadAllText(Path.Combine(root,"player-save.txt"))=="existing progression","save preserved");
            Check(Directory.GetFiles(Path.Combine(root,".perseus-battlecat"),"BELauncher.ini",SearchOption.AllDirectories).Any(path=>File.ReadAllText(path)=="original"),"original backup retained");
            using(var archive=ZipFile.OpenRead(zip)) foreach(var entry in archive.Entries) {
                using(var input=entry.Open()) using(var memory=new MemoryStream()) {
                    input.CopyTo(memory);
                    Check(File.ReadAllBytes(Path.Combine(root,entry.FullName.Replace('/',Path.DirectorySeparatorChar))).SequenceEqual(memory.ToArray()),"exact installed bytes: " + entry.FullName);
                }
            }
            BattleCatInstaller.InstallPackage(root,zip,null,CancellationToken.None); Check(BattleCatInstaller.Ready(root),"repeat install");
            root=Fixture(parent);
            using(var canceled=new CancellationTokenSource()) {
                canceled.Cancel(); Reject(()=>BattleCatInstaller.InstallPackage(root,zip,null,canceled.Token),"pre-canceled install");
            }
            Check(!File.Exists(Path.Combine(root,"BattleCatLauncher.exe")),"canceled install did not deploy");
            string host=Path.Combine(root,"battlecat","host.zip"); Directory.CreateDirectory(Path.GetDirectoryName(host)); File.WriteAllText(host,"original-host");
            using(var canceled=new CancellationTokenSource())
                Reject(()=>BattleCatInstaller.InstallPackage(root,zip,new CancelAfterWrite {Token=canceled},canceled.Token),"mid-install cancellation");
            Check(File.ReadAllText(host)=="original-host" && !File.Exists(Path.Combine(root,"BattleCatLauncher.exe")),"rollback restores original and removes new client");
            string config=Path.Combine(parent,"settings");
            BattleCatInstaller.ConfigureServer(config,"NEXARYSE");
            var serializer=new JavaScriptSerializer(); string settings=Path.Combine(config,"settings.json");
            string before=File.ReadAllText(settings); var data=serializer.Deserialize<Dictionary<string,object>>(before);
            Check((string)data["selected"]==BattleCatInstaller.PerseusServer && (string)data["playerName"]=="NEXARYSE","PERSEUS default and player configured");
            var defaults=((System.Collections.IList)data["servers"]).Cast<Dictionary<string,object>>().ToArray();
            Check(defaults.Length==2 && (string)defaults[0]["name"]=="PERSEUS OFFICIAL" && (string)defaults[0]["address"]==BattleCatInstaller.PerseusServer &&
                (string)defaults[1]["address"]==BattleCatInstaller.BattleCatServer,"both public server addresses configured");
            Check((bool)data["allowHosting"]==false && defaults.All(s=>(bool)s["preferP2p"]==false),"P2P hosting opt in");
            BattleCatInstaller.ConfigureServer(config,"changed"); Check(File.ReadAllText(settings)==before,"repeat configuration preserves choices");
            File.WriteAllText(settings,"{\"servers\":[{\"name\":\"Custom\",\"address\":\"https://custom.example\",\"identity\":{\"key\":\"preserve\"}}],\"selected\":\"https://custom.example\",\"playerName\":\"Existing\",\"allowHosting\":true,\"extra\":42}");
            BattleCatInstaller.ConfigureServer(config,"changed"); data=serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(settings));
            Check(((System.Collections.IList)data["servers"]).Count==3 && (string)data["selected"]=="https://custom.example","custom server and selection preserved");
            Check((string)data["playerName"]=="Existing" && (bool)data["allowHosting"] && (int)data["extra"]==42,"existing settings and unknown fields preserved");
            File.WriteAllText(settings,"{\"servers\":[{\"name\":\"BattleCat Official\",\"address\":\"https://185.246.152.87\",\"identity\":{\"key\":\"preserve\"}}],\"selected\":\"https://185.246.152.87\"}");
            BattleCatInstaller.ConfigureServer(config,"changed"); data=serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(settings));
            var migrated=((System.Collections.IList)data["servers"]).Cast<Dictionary<string,object>>().ToArray();
            Check(migrated.Length==2 && (string)data["selected"]==BattleCatInstaller.BattleCatServer &&
                (string)((Dictionary<string,object>)migrated[0]["identity"])["key"]=="preserve","official-only settings gain PERSEUS without resetting identity or selection");
            File.WriteAllText(settings,"invalid"); Reject(()=>BattleCatInstaller.ConfigureServer(config,"name"),"malformed settings"); Check(File.ReadAllText(settings)=="invalid","malformed settings not reset");
            root=Fixture(parent); File.WriteAllText(Path.Combine(root,"version.txt"),"s02_65"); Reject(()=>BattleCatInstaller.ValidateGame(root),"unsupported game build");
            string bad=Path.Combine(parent,"invalid.zip"); File.WriteAllText(bad,"invalid"); Reject(()=>BattleCatInstaller.VerifyPackage(bad),"corrupt package");
            File.Delete(bad); using(var archive=ZipFile.Open(bad,ZipArchiveMode.Create)) {
                using(var writer=new StreamWriter(archive.CreateEntry("../XDefiant.exe").Open())) writer.Write("invalid");
            }
            Reject(()=>BattleCatInstaller.ValidatePackage(bad),"archive traversal");
            Console.WriteLine("PASS: " + checks + " BattleCat installer checks; no game/client executable was run."); return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
