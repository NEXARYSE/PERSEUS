using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

static class Killzone3Installer {
    internal const string Source = "https://dl3.vimm.net/?mediaId=14617&alt=1&token=cTdZUzcrWmpjMWU2QmlBRCtGbWp5WmZuL3dMT2N1ZmkzRmorRVJrPTo6UVFWOiLh9g%2FOHL6Flu253g%3D%3D";
    internal const long ArchiveSize = 43510701520, IsoSize = 44942688256;
    internal const string ArchiveSha1 = "7EF21DF0ED8EE547FD575E200394C591FBD64021";
    internal static string FindGame(string root) {
        if(!Directory.Exists(root)) return null;
        if(File.Exists(Path.Combine(root,"PS3_GAME/USRDIR/EBOOT.BIN"))) return root;
        var files=Directory.GetFiles(root,"*.iso");
        return files.Length==1 ? files[0] : null;
    }
    internal static string SelectIso(string[] entries,string stage) {
        foreach(string entry in entries) if(!String.IsNullOrWhiteSpace(entry)) XDefiantInstaller.SafePath(stage,entry.TrimEnd('/'));
        var isos=entries.Where(entry=>entry.EndsWith(".iso",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(isos.Length!=1) throw new InvalidDataException("The Killzone 3 archive must contain exactly one ISO.");
        return isos[0];
    }
    sealed class ProgressAdapter : IProgress<BlackOpsIIInstaller.InstallProgress> {
        internal IProgress<BlackOpsIIInstaller.InstallProgress> Target;
        public void Report(BlackOpsIIInstaller.InstallProgress value) {
            if(Target!=null) Target.Report(new BlackOpsIIInstaller.InstallProgress(value.ReadyBytes,ArchiveSize,value.NetworkBytes,value.ReadyFiles,value.TotalFiles,value.Path.Replace("XDefiant","Killzone 3"),value.Fraction));
        }
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string text,double fraction) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(0,ArchiveSize,0,0,1,text,fraction));
    }
    internal static async Task Install(string root,string emulator,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        if(System.Diagnostics.Process.GetProcessesByName("rpcs3").Length!=0) throw new IOException("Close RPCS3 before installing Killzone 3.");
        string rpcRoot=Path.GetDirectoryName(emulator ?? "");
        if(!File.Exists(emulator) || !File.Exists(Path.Combine(rpcRoot,"dev_flash/vsh/module/vsh.self"))) throw new IOException("Select an installed RPCS3 with PS3 firmware before downloading.");
        XDefiantInstaller.SafePath(root,"destination-check"); Directory.CreateDirectory(root);
        string cache=Path.Combine(root,".perseus-killzone3"), archive=Path.Combine(cache,"Killzone3.7z");
        Directory.CreateDirectory(cache);
        using(var installLock=new FileStream(Path.Combine(cache,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            string game=FindGame(root);
            if(game==null) {
                long have=File.Exists(archive)?new FileInfo(archive).Length:0;
                if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).AvailableFreeSpace<Math.Max(0,ArchiveSize-have)+IsoSize+1073741824)
                    throw new IOException("Killzone 3 needs space for both its download and extracted ISO (about 83 GiB before cached data).");
                var adapter=new ProgressAdapter {Target=progress};
                try {await XDefiantInstaller.DownloadArchive(Source,archive,ArchiveSize,adapter,cancel);}
                catch(System.Net.Http.HttpRequestException ex) {throw new IOException("The Killzone 3 download host rejected or could not serve this link. Partial data is retained. The configured token may need renewing.",ex);}
                try {await Task.Run(()=>XDefiantInstaller.VerifyArchive(archive,ArchiveSize,ArchiveSha1,adapter,cancel),cancel);}
                catch(InvalidDataException ex) {
                    File.Move(archive,Path.Combine(cache,"Killzone3.invalid-"+Guid.NewGuid().ToString("N")+".7z"));
                    throw new InvalidDataException("Killzone 3 archive verification failed. The invalid cache was moved aside; Retry starts a fresh download.",ex);
                }
                string stage=Path.Combine(cache,"stage-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage);
                try {
                    Report(progress,"Reading Killzone 3 archive",.93);
                    var listing=await Task.Run(()=>XDefiantInstaller.RunTar("-tf "+Killzone3Setup.Quote(archive),null,cancel),cancel);
                    string entry=SelectIso(listing.ToArray(),stage);
                    var verbose=await Task.Run(()=>XDefiantInstaller.RunTar("-tvf "+Killzone3Setup.Quote(archive),null,cancel),cancel);
                    if(verbose.Any(line=>line.Length>0 && line[0]!='-' && line[0]!='d')) throw new InvalidDataException("Linked or special archive entries are not supported.");
                    string extracted=XDefiantInstaller.SafePath(stage,entry);
                    var extraction=Task.Run(()=>XDefiantInstaller.RunTar("-xf "+Killzone3Setup.Quote(archive)+" -C "+Killzone3Setup.Quote(stage)+" -- "+Killzone3Setup.Quote(entry),null,cancel),cancel);
                    while(!extraction.IsCompleted) {
                        await Task.WhenAny(extraction,Task.Delay(500));
                        long bytes=File.Exists(extracted)?new FileInfo(extracted).Length:0;
                        Report(progress,"Extracting Killzone 3 ISO",.93+.06*Math.Min(1,(double)bytes/IsoSize));
                    }
                    await extraction; cancel.ThrowIfCancellationRequested();
                    if(!File.Exists(extracted) || new FileInfo(extracted).Length!=IsoSize || Killzone3Setup.TitleId(extracted)!="BCUS98234") throw new InvalidDataException("The extracted Killzone 3 ISO failed validation.");
                    game=Path.Combine(root,Path.GetFileName(entry));
                    XDefiantInstaller.SafePath(root,Path.GetFileName(entry));
                    if(File.Exists(game)) throw new IOException("An ISO already exists at the destination; it was not overwritten.");
                    File.Move(extracted,game);
                } finally {if(Directory.Exists(stage)) Directory.Delete(stage,true);}
            }
            cancel.ThrowIfCancellationRequested();
            Report(progress,"Registering Killzone 3 in RPCS3",.99);
            Killzone3Setup.Configure(root,new Killzone3Setup.Link {Game=game,Emulator=emulator});
            if(File.Exists(archive)) File.Delete(archive);
            Report(progress,"Killzone 3 installed and linked",1);
        }
    }
}
