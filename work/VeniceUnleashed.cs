using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class VeniceUnleashedInstaller {
    internal const string PackageUrl="https://veniceunleashed.net/files/vu.zip";
    internal const string PackageHash="1F0178190BA9DDA7FC6340209C2A3846561AA47BF2A2D2BB0295584D2D689F4A";
    internal const long PackageSize=88247893, ExpandedSize=251493860;
    internal static string ClientFolder(string game) {return Path.Combine(game,".perseus-clients","venice-unleashed");}
    internal static void ValidateGame(string game) {
        if(String.IsNullOrWhiteSpace(game) || !File.Exists(Path.Combine(game,"bf3.exe")) || !Directory.Exists(Path.Combine(game,"Data")))
            throw new IOException("Select the completed Battlefield 3 installation containing bf3.exe and its Data folder. Finish installation in the EA app first.");
    }
    internal static bool Ready(string game) {
        try {
            ValidateGame(game); string root=ClientFolder(game);
            return new[]{"vu.exe","vubin/vu-core.dll","vubin/veniceext.dll","vu/ui.vuic","cacert.pem"}.All(file=>File.Exists(Path.Combine(root,file)));
        } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;} catch(ArgumentException) {return false;}
    }
    internal static ProcessStartInfo StartInfo(string game) {
        if(!Ready(game)) throw new IOException("Use Battlefield 3 Setup to install Venice Unleashed first.");
        string root=ClientFolder(game);
        return new ProcessStartInfo(Path.Combine(root,"vu.exe"),"-gamepath \""+Path.GetFullPath(game).Replace('\\','/')+"\"") {WorkingDirectory=root,UseShellExecute=true};
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string message,double fraction,long received=0) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(received,PackageSize,received,0,1,message,fraction));
    }
    internal static void VerifyPackage(string path) {
        using(var file=File.OpenRead(path)) using(var hash=SHA256.Create())
            if(file.Length!=PackageSize || BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=PackageHash)
                throw new InvalidDataException("The official VU package differs from the verified build. Update PERSEUS before retrying.");
    }
    internal static void InstallPackage(string game,string path,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(game); VerifyPackage(path);
        string root=ClientFolder(game);
        XDefiantInstaller.SafePath(root,"vu.exe");
        if(Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()) throw new IOException("An incomplete VU folder already exists. Preserve it or select another game folder before retrying.");
        string stage=root+"-stage-"+Guid.NewGuid().ToString("N"); Directory.CreateDirectory(stage);
        try {
            using(var zip=ZipFile.OpenRead(path)) {
                long total=0; var seen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var entry in zip.Entries) {
                    string name=entry.FullName.TrimEnd('/');
                    XDefiantInstaller.SafePath(stage,name);
                    if(!seen.Add(name) || (entry.ExternalAttributes>>16&0xf000)==0xa000) throw new InvalidDataException("Invalid VU archive entry.");
                    total=checked(total+entry.Length);
                    if(total>ExpandedSize) throw new InvalidDataException("VU archive exceeds its expected size.");
                }
                if(total!=ExpandedSize || !new[]{"vu.exe","vubin/vu-core.dll","vubin/veniceext.dll","vu/ui.vuic","cacert.pem"}.All(seen.Contains)) throw new InvalidDataException("Incomplete VU archive.");
                long written=0;
                foreach(var entry in zip.Entries) {
                    token.ThrowIfCancellationRequested();
                    if(entry.FullName.EndsWith("/")) continue;
                    string target=XDefiantInstaller.SafePath(stage,entry.FullName); Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target); written+=entry.Length;
                    Report(progress,"Installing Venice Unleashed",.85+.14*written/ExpandedSize,PackageSize);
                }
            }
            token.ThrowIfCancellationRequested();
            if(Directory.Exists(root)) Directory.Delete(root); // only an empty managed folder reaches this point
            Directory.Move(stage,root);
        } finally {if(Directory.Exists(stage)) Directory.Delete(stage,true);}
        if(!Ready(game)) throw new IOException("VU installation did not pass validation.");
    }
    internal static async Task Install(string game,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(game);
        if(Ready(game)) {Report(progress,"Venice Unleashed is ready",1);return;}
        string root=ClientFolder(game);
        XDefiantInstaller.SafePath(root,"vu.exe");
        if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(game))).AvailableFreeSpace<PackageSize+ExpandedSize+104857600) throw new IOException("Not enough space to install Venice Unleashed.");
        string cache=Path.Combine(game,".perseus-vu-download"); Directory.CreateDirectory(cache);
        string archive=Path.Combine(cache,"vu.zip");
        using(var gate=new FileStream(Path.Combine(cache,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(!File.Exists(archive) || new FileInfo(archive).Length!=PackageSize) {
                using(var http=new HttpClient {Timeout=TimeSpan.FromMinutes(3)})
                using(var response=await http.GetAsync(PackageUrl,HttpCompletionOption.ResponseHeadersRead,token)) {
                    response.EnsureSuccessStatusCode();
                    if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=PackageSize) throw new InvalidDataException("VU's package changed. Update PERSEUS before retrying.");
                    using(var input=await response.Content.ReadAsStreamAsync())
                    using(var output=new FileStream(archive,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)) {
                        var buffer=new byte[65536]; long received=0; int count;
                        while((count=await input.ReadAsync(buffer,0,buffer.Length,token))>0) {
                            if(received+count>PackageSize) throw new InvalidDataException("Oversized VU package.");
                            await output.WriteAsync(buffer,0,count,token); received+=count;
                            Report(progress,"Downloading Venice Unleashed",.85*received/PackageSize,received);
                        }
                    }
                }
            }
            Report(progress,"Verifying Venice Unleashed",.85,PackageSize);
            try {await Task.Run(()=>InstallPackage(game,archive,progress,token),token);}
            catch(InvalidDataException) {if(File.Exists(archive)) File.Move(archive,Path.Combine(cache,"vu.invalid-"+Guid.NewGuid().ToString("N")+".zip"));throw;}
            if(File.Exists(archive)) File.Delete(archive);
            Report(progress,"Venice Unleashed installed",1,PackageSize);
        }
    }
}

partial class Launcher {
    const string Battlefield3DownloadUrl="https://www.ea.com/games/battlefield/battlefield-3";
    void ShowVeniceSetup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup Battlefield 3",520,292)) {
            var options=new System.Collections.Generic.List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link Battlefield 3 and install Venice Unleashed.",66,true,options);options.Add(existing);existing.Checked=true;
            var source=CatalogChoice(dialog,"Download the game","Open Battlefield 3 on EA to install the base game.",142,!Offline,options);options.Add(source);
            CatalogDialogButtons(dialog,"Continue"); if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            download=source.Checked;
        }
        if(download) {OpenTarget(Battlefield3DownloadUrl);return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select Battlefield 3 (containing bf3.exe)",CatalogFolder(game));
            if(folder==null) return;
            VeniceUnleashedInstaller.ValidateGame(folder);
            if(VeniceUnleashedInstaller.Ready(folder)) {StoreGamePlacement(game,folder,0);ShowPage();}
            else if(Offline) Error("Connect to the internet to install Venice Unleashed.",null);
            else StartCatalogDownload(game,folder,new string[0],true);
        } catch(Exception ex) {Error("Could not set up Battlefield 3.",ex);}
    }
    void StartVenice(CatalogGame game) {
        try {var start=VeniceUnleashedInstaller.StartInfo(CatalogFolder(game));OpenTarget(start.FileName,start.Arguments);}
        catch(Exception ex) {Error("Could not open Venice Unleashed.",ex);}
    }
}
