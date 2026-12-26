using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class MarneInstaller {
    internal const string PackageUrl="https://cdn.marne.io/dispatch/releases/1.0.0/Dispatch.exe";
    internal const string PackageHash="6ED1EB7F136E6EFB12E43B590D3DDC0A4BF2827E1A2FCEAD74C661AE4431E1E5";
    internal const long PackageSize=425272;
    internal static string InstalledClientPath {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Dispatch","Dispatch.exe");}}
    internal static string BootstrapPath(string folder) {return Path.Combine(folder,".perseus-clients","marne","Dispatch.exe");}
    internal static string ClientPath(string folder) {return File.Exists(InstalledClientPath)?InstalledClientPath:BootstrapPath(folder);}
    internal static void ValidateGame(string folder,string gameId="bf1") {
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,gameId+".exe")) || !Directory.Exists(Path.Combine(folder,"Data")))
            throw new IOException("Select the completed game installation containing its executable and Data. Finish installing through EA or Steam first.");
    }
    internal static bool Ready(string folder,string gameId="bf1") {
        try {ValidateGame(folder,gameId);return File.Exists(ClientPath(folder));}
        catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;} catch(ArgumentException) {return false;}
    }
    internal static ProcessStartInfo StartInfo(string folder,string gameId="bf1") {
        if(!Ready(folder,gameId)) throw new IOException("Set up Battlefield 1 and DISPATCH first.");
        string client=ClientPath(Path.GetFullPath(folder));
        return new ProcessStartInfo(client) {WorkingDirectory=Path.GetDirectoryName(client),UseShellExecute=true};
    }
    internal static void VerifyPackage(string path) {
        if(new FileInfo(path).Length!=PackageSize) throw new InvalidDataException("DISPATCH's package changed. Update PERSEUS before retrying.");
        using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=PackageHash) throw new InvalidDataException("DISPATCH package verification failed.");
    }
    internal static async Task Install(string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token,string gameId="bf1") {
        ValidateGame(folder,gameId);
        if(Ready(folder,gameId)) {Report(progress,"DISPATCH is ready",1,PackageSize);return;}
        string client=BootstrapPath(folder),root=Path.GetDirectoryName(client);
        XDefiantInstaller.SafePath(root,"Dispatch.exe");
        Directory.CreateDirectory(root);
        using(var gate=new FileStream(Path.Combine(root,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(Ready(folder,gameId)) {Report(progress,"DISPATCH is ready",1,PackageSize);return;}
            string part=client+".part";XDefiantInstaller.SafePath(root,"Dispatch.exe.part");
            using(var http=new HttpClient {Timeout=TimeSpan.FromMinutes(3)})
            using(var response=await http.GetAsync(PackageUrl,HttpCompletionOption.ResponseHeadersRead,token)) {
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=PackageSize) throw new InvalidDataException("DISPATCH's package changed. Update PERSEUS before retrying.");
                using(var input=await response.Content.ReadAsStreamAsync())
                using(var output=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)) {
                    byte[] buffer=new byte[65536];long received=0;int count;
                    while((count=await input.ReadAsync(buffer,0,buffer.Length,token))>0) {
                        received+=count;if(received>PackageSize) throw new InvalidDataException("Oversized DISPATCH package.");
                        await output.WriteAsync(buffer,0,count,token);Report(progress,"Downloading MARNE / DISPATCH",.9*received/PackageSize,received);
                    }
                }
            }
            VerifyPackage(part);token.ThrowIfCancellationRequested();
            XDefiantInstaller.SafePath(root,"Dispatch.exe");File.Move(part,client);
            Report(progress,"DISPATCH installed — finish MARNE setup in its window",1,PackageSize);
        }
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string text,double fraction,long bytes) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(bytes,PackageSize,bytes,0,1,text,fraction));
    }
}

partial class Launcher {
    const string Battlefield1DownloadUrl="https://www.ea.com/games/battlefield/battlefield-1";
    void ShowMarneSetup(CatalogGame game) {
        bool download;string project=game.Id=="bfv"?"TONGA":"MARNE";
        using(var dialog=CatalogDialog("Setup "+game.Title,520,350)) {
            var options=new System.Collections.Generic.List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link "+game.Title+" and install "+project+" / DISPATCH.",66,true,options);options.Add(existing);existing.Checked=true;
            var source=CatalogChoice(dialog,"Download the game","Open "+game.Title+" on EA to install the base game.",142,!Offline,options);options.Add(source);
            var note=Copy("DISPATCH opens after setup. Select "+project+", confirm the game folder, and install its files when prompted. A licensed copy of the selected game is required.",9,Muted);
            note.AutoSize=false;note.SetBounds(24,218,470,55);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK) return;download=source.Checked;
        }
        if(download) {OpenTarget(game.Id=="bfv"?BattlefieldVDownloadUrl:Battlefield1DownloadUrl);return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select "+game.Title+" (containing "+game.Executables[0]+")",CatalogFolder(game));if(folder==null) return;
            MarneInstaller.ValidateGame(folder,game.Id);
            if(MarneInstaller.Ready(folder,game.Id)) {StoreGamePlacement(game,folder,0);ShowPage();StartMarne(game);}
            else if(Offline) Error("Connect to install MARNE / DISPATCH.",null);
            else StartCatalogDownload(game,folder,new string[0],true);
        } catch(Exception ex) {Error("Could not set up "+game.Title+".",ex);}
    }
    void StartMarne(CatalogGame game) {
        try {var start=MarneInstaller.StartInfo(CatalogFolder(game),game.Id);OpenTarget(start.FileName);}
        catch(Exception ex) {Error("Could not open MARNE / DISPATCH.",ex);}
    }
}
