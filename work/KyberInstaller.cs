using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class KyberInstaller {
    internal const string PackageUrl="https://api.prod.kyber.gg/download/kyber-installer-win64.zip";
    internal const string PackageHash="C313B08825CF115DF43B3757D0BD08806B309F3023C3C7436D7201BB8300DB55";
    internal const long PackageSize=97571328;
        internal static string ClientPath {get {
        foreach(var root in new[] {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")}) {
            var path=Path.Combine(root,"KYBER Launcher","kyber_launcher.exe");if(File.Exists(path))return path;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"KYBER Launcher","kyber_launcher.exe");
    }}
    internal static void ValidateGame(string folder) {
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,"starwarsbattlefrontii.exe")) || !Directory.Exists(Path.Combine(folder,"Data")))
            throw new IOException("Select a completed STAR WARS Battlefront II installation containing starwarsbattlefrontii.exe and Data. Install STAR WARS Battlefront II using EA or Steam first.");
    }
    internal static bool Ready(string folder) {
        try {ValidateGame(folder);return File.Exists(ClientPath);} catch(IOException) {return false;}
    }
    internal static void VerifyPackage(string path) {
        if(new FileInfo(path).Length!=PackageSize) throw new InvalidDataException("Kyber's installer changed. Update PERSEUS before retrying.");
        using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=PackageHash) throw new InvalidDataException("Kyber installer verification failed.");
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string message,double fraction,long bytes=0) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(bytes,PackageSize,bytes,0,1,message,fraction));
    }
    internal static async Task Install(string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(folder);
        if(Ready(folder)) {Report(progress,"KYBER is ready",1);return;}
        string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","downloads","kyber-verified");
        Directory.CreateDirectory(cache);
        string package=Path.Combine(cache,"Kyber-setup.zip");
        using(var gate=new FileStream(Path.Combine(cache,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            using(var http=new HttpClient {Timeout=TimeSpan.FromMinutes(5)})
            using(var response=await http.GetAsync(PackageUrl,HttpCompletionOption.ResponseHeadersRead,token)) {
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=PackageSize) throw new InvalidDataException("Kyber's installer changed. Update PERSEUS before retrying.");
                using(var input=await response.Content.ReadAsStreamAsync())
                using(var output=new FileStream(package,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)) {
                    byte[] buffer=new byte[65536];long received=0;int count;
                    while((count=await input.ReadAsync(buffer,0,buffer.Length,token))>0) {
                        received+=count;if(received>PackageSize) throw new InvalidDataException("Oversized Kyber installer.");
                        await output.WriteAsync(buffer,0,count,token);
                        Report(progress,"Downloading KYBER",.85*received/PackageSize,received);
                    }
                }
            }
            VerifyPackage(package);token.ThrowIfCancellationRequested();
            string installer=Path.Combine(cache,"KyberLauncherInstaller.exe");
            using(var zip=System.IO.Compression.ZipFile.OpenRead(package)) {
                var entry=zip.GetEntry("KyberLauncherInstaller.exe");
                if(entry==null || entry.Length!=98203824)throw new InvalidDataException("Unexpected KYBER installer archive.");
                XDefiantInstaller.SafePath(cache,"KyberLauncherInstaller.exe");
                using(var input=entry.Open()) using(var output=File.Create(installer))input.CopyTo(output);
            }
            Report(progress,"Complete the official KYBER installer, then close it to continue",.9,PackageSize);
            // Use the vendor's interactive setup: never accept terms, bypass Windows
            // warnings, copy account credentials, or suppress ownership/access checks.
            using(var process=Process.Start(new ProcessStartInfo(installer) {UseShellExecute=true,WorkingDirectory=cache,WindowStyle=ProcessWindowStyle.Normal})) {
                if(process==null) throw new IOException("Kyber setup did not start.");
                await Task.Run(()=>process.WaitForExit());
                if(process.ExitCode!=0) throw new IOException("Kyber setup was cancelled or failed.");
            }
            token.ThrowIfCancellationRequested();
            if(!Ready(folder)) throw new IOException("Kyber was not found in its default per-user location. Run setup with its default installation location, then retry.");
            Report(progress,"KYBER installed",1,PackageSize);
        }
    }
}

partial class Launcher {
    const string BattlefrontDownloadUrl="https://www.ea.com/games/starwars/star-wars-battlefront-2";
    void ShowKyberSetup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup STAR WARS Battlefront II",520,350)) {
            var options=new System.Collections.Generic.List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link STAR WARS Battlefront II and install KYBER.",66,true,options);options.Add(existing);existing.Checked=true;
            var source=CatalogChoice(dialog,"Download the game","Open STAR WARS Battlefront II on EA to install the base game.",142,!Offline,options);options.Add(source);
            var note=Copy("KYBER sign-in and STAR WARS Battlefront II ownership are required. Complete the official installer when prompted.",9,Muted);
            note.AutoSize=false;note.SetBounds(24,218,470,55);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK) return;download=source.Checked;
        }
        if(download) {OpenTarget(BattlefrontDownloadUrl);return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select STAR WARS Battlefront II (containing starwarsbattlefrontii.exe)",CatalogFolder(game));if(folder==null) return;
            KyberInstaller.ValidateGame(folder);
            if(KyberInstaller.Ready(folder)) {StoreGamePlacement(game,folder,0);ShowPage();}
            else if(Offline) Error("Connect to install KYBER.",null);
            else StartCatalogDownload(game,folder,new string[0],true);
        } catch(Exception ex) {Error("Could not set up STAR WARS Battlefront II.",ex);}
    }
    void StartKyber(CatalogGame game) {
        try {
            if(!KyberInstaller.Ready(CatalogFolder(game))) throw new IOException("Set up STAR WARS Battlefront II and KYBER first.");
            OpenTarget(KyberInstaller.ClientPath);
        } catch(Exception ex) {Error("Could not open KYBER.",ex);}
    }
}
