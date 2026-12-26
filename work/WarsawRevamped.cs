using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class WarsawRevampedInstaller {
    internal const string PackageUrl="https://cdn.warsaw.gg/launcher/Warsaw%20Revamped_2.0.3820_x64-setup.exe";
    internal const string PackageHash="95F82CAF17A8065FB5B510EB97D7C8EE7DCA37A2D9DF7152D18B2235EF422961";
    internal const long PackageSize=11298472;
    internal static string ClientPath {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Warsaw Revamped","Warsaw Revamped.exe");}}
    internal static void ValidateGame(string folder) {
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,"bf4.exe")) || !Directory.Exists(Path.Combine(folder,"Data")))
            throw new IOException("Select a completed Battlefield 4 installation containing bf4.exe and Data. Install Battlefield 4 using EA or Steam first.");
    }
    internal static bool Ready(string folder) {
        try {ValidateGame(folder);return File.Exists(ClientPath);} catch(IOException) {return false;}
    }
    internal static void VerifyPackage(string path) {
        if(new FileInfo(path).Length!=PackageSize) throw new InvalidDataException("Warsaw's installer changed. Update PERSEUS before retrying.");
        using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=PackageHash) throw new InvalidDataException("Warsaw installer verification failed.");
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string message,double fraction,long bytes=0) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(bytes,PackageSize,bytes,0,1,message,fraction));
    }
    internal static async Task Install(string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(folder);
        if(Ready(folder)) {Report(progress,"Warsaw Revamped is ready",1);return;}
        string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","downloads","warsaw-2.0.3820");
        Directory.CreateDirectory(cache);
        string package=Path.Combine(cache,"Warsaw-setup.exe");
        using(var gate=new FileStream(Path.Combine(cache,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            using(var http=new HttpClient {Timeout=TimeSpan.FromMinutes(5)})
            using(var response=await http.GetAsync(PackageUrl,HttpCompletionOption.ResponseHeadersRead,token)) {
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=PackageSize) throw new InvalidDataException("Warsaw's installer changed. Update PERSEUS before retrying.");
                using(var input=await response.Content.ReadAsStreamAsync())
                using(var output=new FileStream(package,FileMode.Create,FileAccess.Write,FileShare.None,65536,true)) {
                    byte[] buffer=new byte[65536];long received=0;int count;
                    while((count=await input.ReadAsync(buffer,0,buffer.Length,token))>0) {
                        received+=count;if(received>PackageSize) throw new InvalidDataException("Oversized Warsaw installer.");
                        await output.WriteAsync(buffer,0,count,token);
                        Report(progress,"Downloading Warsaw Revamped",.85*received/PackageSize,received);
                    }
                }
            }
            VerifyPackage(package);token.ThrowIfCancellationRequested();
            Report(progress,"Complete the official Warsaw installer, then close it to continue",.9,PackageSize);
            // Use the vendor's interactive setup: never accept terms, bypass Windows
            // warnings, copy account credentials, or suppress ownership/access checks.
            using(var process=Process.Start(new ProcessStartInfo(package) {UseShellExecute=true,WorkingDirectory=cache,WindowStyle=ProcessWindowStyle.Normal})) {
                if(process==null) throw new IOException("Warsaw setup did not start.");
                await Task.Run(()=>process.WaitForExit());
                if(process.ExitCode!=0) throw new IOException("Warsaw setup was cancelled or failed.");
            }
            token.ThrowIfCancellationRequested();
            if(!Ready(folder)) throw new IOException("Warsaw was not found in its default per-user location. Run setup with its default installation location, then retry.");
            Report(progress,"Warsaw Revamped installed",1,PackageSize);
        }
    }
}

partial class Launcher {
    void ShowWarsawSetup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup Battlefield 4",520,350)) {
            var options=new System.Collections.Generic.List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link Battlefield 4 and install Warsaw Revamped.",66,true,options);options.Add(existing);existing.Checked=true;
            var source=CatalogChoice(dialog,"Download the game","Open Battlefield 4 on EA to install the base game.",142,!Offline,options);options.Add(source);
            var note=Copy("Warsaw sign-in, early access and Battlefield 4 ownership are required. Complete the official installer when prompted.",9,Muted);
            note.AutoSize=false;note.SetBounds(24,218,470,55);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK) return;download=source.Checked;
        }
        if(download) {OpenTarget("https://www.ea.com/games/battlefield/battlefield-4");return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select Battlefield 4 (containing bf4.exe)",CatalogFolder(game));if(folder==null) return;
            WarsawRevampedInstaller.ValidateGame(folder);
            if(WarsawRevampedInstaller.Ready(folder)) {StoreGamePlacement(game,folder,0);ShowPage();}
            else if(Offline) Error("Connect to install Warsaw Revamped.",null);
            else StartCatalogDownload(game,folder,new string[0],true);
        } catch(Exception ex) {Error("Could not set up Battlefield 4.",ex);}
    }
    void StartWarsaw(CatalogGame game) {
        try {
            if(!WarsawRevampedInstaller.Ready(CatalogFolder(game))) throw new IOException("Set up Battlefield 4 and Warsaw Revamped first.");
            OpenTarget(WarsawRevampedInstaller.ClientPath);
        } catch(Exception ex) {Error("Could not open Warsaw Revamped.",ex);}
    }
}
