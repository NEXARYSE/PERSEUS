using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Installs supplied archives only. Never executes their scripts or binaries.
static class MwiiiArchives {
    internal const string GamePage = "https://gofile.io/d/IWx3Fk14";
    internal const string ClientResource = "MWIII.Lumen.2.0.1.rar";
    internal const string ClientSha256 = "446B9DB2A2339536D9BAF461D53ECB260BC7813404C82E173BDF97AD44412F9D";
    internal const string Pending = ".perseus-mwiii-installing";
    static string Quote(string value) {
        if (value.IndexOfAny(new[] {'\"','\r','\n','\0'}) >= 0) throw new IOException("Unsupported path characters.");
        return "\"" + value.TrimEnd('\\') + "\"";
    }
    internal static string Relative(string value) {
        value = value.Replace('\\','/').TrimEnd('/');
        if (String.IsNullOrWhiteSpace(value) || value.Length > 230 || value.StartsWith("/") ||
            value.IndexOfAny(new[] {':','\r','\n','\0','*','?','\"','<','>','|'}) >= 0)
            throw new IOException("Unsafe archive entry.");
        foreach (string part in value.Split('/')) {
            string stem = part.Split('.')[0].ToUpperInvariant();
            if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") ||
                new[] {"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(stem) ||
                part.StartsWith(".perseus",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unsafe archive entry: " + value);
        }
        return value;
    }
    static void NoLinks(string path) {
        for (var item = new DirectoryInfo(Path.GetFullPath(path)); item != null; item = item.Parent)
            if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose an installation path without directory links.");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked destination files are not supported.");
    }
    static string At(string folder,string relative) {
        string result = Path.Combine(folder,Relative(relative).Replace('/',Path.DirectorySeparatorChar));
        NoLinks(result); return result;
    }
    static string Tar(string arguments,CancellationToken token) {
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"tar.exe");
        if (!File.Exists(exe)) throw new IOException("Windows tar.exe is required for automatic RAR extraction. Update Windows or extract the archives manually.");
        using (var process = new Process {StartInfo = new ProcessStartInfo(exe,arguments) {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8}}) {
            var output = new StringBuilder(); var errors = new StringBuilder(); bool oversized=false;
            process.OutputDataReceived += delegate(object sender,DataReceivedEventArgs e) {
                if(e.Data==null)return; lock(output) {if(output.Length<8388608)output.AppendLine(e.Data);else oversized=true;}
            };
            process.ErrorDataReceived += delegate(object sender,DataReceivedEventArgs e) {
                if(e.Data==null)return; lock(errors) {if(errors.Length<8192)errors.AppendLine(e.Data);}
            };
            token.ThrowIfCancellationRequested(); process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
            while(!process.WaitForExit(200)) {
                if(token.IsCancellationRequested || oversized) {
                    try {process.Kill();} catch(InvalidOperationException){}
                    process.WaitForExit(); token.ThrowIfCancellationRequested(); throw new IOException("Archive inventory is too large.");
                }
            }
            process.WaitForExit(); token.ThrowIfCancellationRequested();
            if(oversized)throw new IOException("Archive inventory is too large.");
            if(process.ExitCode!=0)throw new IOException("Archive extraction failed; no game was launched. " + errors.ToString().Trim());
            return output.ToString();
        }
    }
    internal static string[] Inventory(string archive,CancellationToken token) {
        var entries = Tar("-tf " + Quote(archive),token).Split(new[] {'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(Relative).ToArray();
        if(entries.Length==0 || entries.Length>100000 || entries.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=entries.Length)
            throw new IOException("Empty, oversized, or ambiguous archive inventory.");
        // Verbose listing exposes file type. Refuse symbolic/hard links and special entries.
        var verbose = Tar("-tvf " + Quote(archive),token).Split(new[] {'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(verbose.Length!=entries.Length || verbose.Any(line=>line.Length<10 || (line[0]!='-' && line[0]!='d') || line.Contains(" link to ") || line.Contains(" -> ")))
            throw new IOException("Archive contains links, unsupported file types, or unrecognized metadata.");
        return entries;
    }
    internal static string FindGameRoot(string stage) {
        var matches = Directory.GetFiles(stage,"cod23-cod.exe",SearchOption.AllDirectories);
        if(matches.Length!=1)throw new IOException("The game archive must contain exactly one cod23-cod.exe.");
        string root = Path.GetDirectoryName(matches[0]);
        if(!Directory.Exists(Path.Combine(root,"zone")) || !Directory.Exists(Path.Combine(root,"main")))
            throw new IOException("The archive does not contain the expected MWIII game folders.");
        return root;
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string text,double fraction) {
        if(progress!=null)progress.Report(new BlackOpsIIInstaller.InstallProgress(0,0,0,0,0,text,fraction));
    }
    internal static void Commit(string stage,string folder,string backup,CancellationToken token) {
        NoLinks(stage); NoLinks(folder); NoLinks(backup);
        var files=Directory.GetFiles(stage,"*",SearchOption.AllDirectories);
        foreach(string source in files) {
            token.ThrowIfCancellationRequested(); NoLinks(source);
            string relative=source.Substring(stage.TrimEnd(Path.DirectorySeparatorChar).Length+1);
            string target=At(folder,relative); Directory.CreateDirectory(Path.GetDirectoryName(target));
            string saved=null;
            if(File.Exists(target)) {
                saved=At(backup,relative); Directory.CreateDirectory(Path.GetDirectoryName(saved)); File.Move(target,saved);
            }
            try {File.Move(source,target);} catch {
                if(saved!=null && !File.Exists(target))File.Move(saved,target); throw;
            }
        }
    }
    internal static async Task Install(string folder,string gameArchive,string clientArchive,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        await Task.Run(delegate {
            folder=Path.GetFullPath(folder); NoLinks(folder);
            if(!File.Exists(clientArchive) || new FileInfo(clientArchive).Length!=25584011 ||
                !LauncherContent.FileHash(clientArchive).Equals(ClientSha256,StringComparison.OrdinalIgnoreCase))
                throw new IOException("The Lumen archive does not match this PERSEUS release. Update PERSEUS or select the original supplied archive.");
            foreach(var process in Process.GetProcessesByName("cod23-cod"))using(process)
                if(!process.HasExited)throw new IOException("Close MWIII before extracting or changing its installation.");
            if(gameArchive==null && (!File.Exists(Path.Combine(folder,"cod23-cod.exe")) || !Directory.Exists(Path.Combine(folder,"zone")) || !Directory.Exists(Path.Combine(folder,"main"))))
                throw new IOException("Select an existing MWIII game root or the downloaded game archive.");
            if(gameArchive!=null && (!File.Exists(gameArchive) || new FileInfo(gameArchive).Length!=107991066535L))
                throw new IOException("Select the completed GoFile game archive (107,991,066,535 bytes).");
            Directory.CreateDirectory(folder);
            string stage=Path.Combine(folder,".perseus-mwiii-stage-"+Guid.NewGuid().ToString("N"));
            string backup=Path.Combine(folder,".perseus-backups","mwiii-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
            string marker=Path.Combine(folder,Pending);
            using(var lease=new FileStream(Path.Combine(folder,".perseus-mwiii-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                Directory.CreateDirectory(stage);
                try {
                    Report(progress,"Inspecting archive paths",.02);
                    Inventory(clientArchive,token); if(gameArchive!=null)Inventory(gameArchive,token);
                    // Conservative staging allowance; no existing files are removed to make room.
                    long required=gameArchive==null?1073741824L:268435456000L;
                    if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<required)
                        throw new IOException("The selected drive needs at least "+(required/1073741824L)+" GiB free for staging and backups.");
                    File.WriteAllText(marker,"Archive installation in progress; do not launch. Backups: "+backup);
                    if(gameArchive!=null) {
                        string gameStage=Path.Combine(stage,"game"); Directory.CreateDirectory(gameStage);
                        Report(progress,"Extracting game archive — this may take a while",.08);
                        Tar("-xf "+Quote(gameArchive)+" -C "+Quote(gameStage)+" --no-same-owner --no-same-permissions",token);
                        Report(progress,"Installing game files and preserving replaced files",.65);
                        Commit(FindGameRoot(gameStage),folder,backup,token);
                    }
                    string clientStage=Path.Combine(stage,"client"); Directory.CreateDirectory(clientStage);
                    Report(progress,"Extracting Lumen",.82);
                    Tar("-xf "+Quote(clientArchive)+" -C "+Quote(clientStage)+" --no-same-owner --no-same-permissions",token);
                    if(!File.Exists(Path.Combine(clientStage,"_StartGame_Rel.bat")) || !File.Exists(Path.Combine(clientStage,"XInput9_1_0.dll")))
                        throw new IOException("The client archive is missing expected files.");
                    Commit(clientStage,folder,backup,token);
                    File.WriteAllText(Path.Combine(folder,".perseus-mwiii-client.txt"),"Lumen 2.0.1\nSHA256 "+ClientSha256+"\nGame source: "+GamePage+"\nInstalled files only; launch and multiplayer not verified.");
                    File.Delete(marker); Report(progress,"Game files and Lumen extracted; nothing launched",1);
                } finally {
                    string expected=folder.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                    if(!Path.GetFullPath(stage).StartsWith(expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Staging cleanup escaped the installation folder.");
                    NoLinks(stage); if(Directory.Exists(stage))Directory.Delete(stage,true);
                }
            }
        },token).ConfigureAwait(false);
    }
}

// Delegates to the user's existing launch script. No game files or launch
// scripts are copied, patched, repaired, or rewritten on Play.
static class MwiiiClient {
    internal const string StartScript="_StartGame_Rel.bat";
    internal static readonly string[] RequiredFiles={"cod23-cod.exe",StartScript,"XInput9_1_0.dll","bootstrapper.exe","bootstrap.data.bin","Randgrid.sys"};
    internal static void Validate(string folder) {
        if(String.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))throw new IOException("Link your existing MWIII game folder first.");
        folder=Path.GetFullPath(folder);
        if(File.Exists(Path.Combine(folder,MwiiiArchives.Pending)))throw new IOException("MWIII extraction is incomplete. Finish setup before playing.");
        foreach(string name in RequiredFiles) {
            string file=Path.Combine(folder,name);
            if(!File.Exists(file) || new FileInfo(file).Length==0)throw new IOException("Lumen installation is incomplete: missing "+name+". Select the game root or finish setup.");
        }
        foreach(string name in new[]{"main","zone","jupiter"})
            if(!Directory.Exists(Path.Combine(folder,name)))throw new IOException("The MWIII game root is missing its "+name+" folder.");
    }
    internal static bool Ready(string folder) {
        try {Validate(folder);return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(ArgumentException){return false;}
    }
    internal static ProcessStartInfo StartInfo(string folder) {
        Validate(folder);folder=Path.GetFullPath(folder);
        return new ProcessStartInfo(Path.Combine(folder,StartScript)) {UseShellExecute=true,WorkingDirectory=folder,WindowStyle=ProcessWindowStyle.Normal};
    }
}

partial class Launcher {
    void LinkExistingMwiii(CatalogGame game,Form owner=null) {
        using(var picker=new FolderBrowserDialog {Description="Select your working MWIII root containing cod23-cod.exe and _StartGame_Rel.bat. Linking does not install or change game files.",ShowNewFolderButton=false,SelectedPath=CatalogFolder(game)}) {
            if(picker.ShowDialog(owner??this)!=DialogResult.OK)return;
            try {MwiiiClient.Validate(picker.SelectedPath);StoreGamePlacement(game,picker.SelectedPath,0);ShowPage();}
            catch(Exception ex){Error("Could not link this MWIII installation.",ex);}
        }
    }
    void StartMwiiiClient(CatalogGame game) {
        try {
            var start=MwiiiClient.StartInfo(CatalogFolder(game));
            foreach(var process in Process.GetProcessesByName("cod23-cod"))using(process)
                if(!process.HasExited)throw new IOException("MWIII is already running. Return to the game instead of starting a second instance.");
            string vpn=RadminVpn.InstalledExecutable();
            if(vpn==null) {ShowMwiiiNetworkingSetup();vpn=RadminVpn.InstalledExecutable();if(vpn==null)throw new IOException("Install Radmin VPN before using this MWIII LAN setup.");}
            bool vpnRunning=false;
            foreach(var process in Process.GetProcessesByName("RvRvpnGui"))using(process)if(!process.HasExited)vpnRunning=true;
            if(!vpnRunning)OpenTarget(vpn);
            Process.Start(start);
            WriteLog("Requested Lumen launch using the installed startup script. Working directory: "+start.WorkingDirectory);
        }catch(Exception ex){WriteLog("Lumen launch failed: "+ex.Message);Error("Could not start Lumen.",ex);}
    }
    void ShowMwiiiArchiveSetup(CatalogGame game) {
        if(RadminVpn.InstalledExecutable()==null) {
            ShowMwiiiNetworkingSetup();
            if(RadminVpn.InstalledExecutable()==null) {Error("Radmin VPN must be installed before MWIII LAN setup can continue.",null);return;}
        }
        using(var dialog=CatalogDialog("Setup Modern Warfare III (2023) · Lumen",600,501))
        using(var cancel=new CancellationTokenSource()) {
            var note=Copy("Already have a working Lumen installation? Use Link existing MWIII folder below. Linking does not reinstall or change game files.\n\nOtherwise, download the game from GoFile in your browser, then select the completed archive for automatic extraction.\n\nRadmin VPN is required. Join NEXAVERSE with the password supplied by your host. First-time network joining is manual. Play uses the installed Lumen startup script.",10,Muted);
            note.AutoSize=false;note.SetBounds(24,64,550,178);
            var download=Action("Download the game (GoFile)",delegate {try{OpenTarget(MwiiiArchives.GamePage);}catch(Exception ex){Error("Could not open GoFile.",ex);}},true);
            download.AutoSize=false;download.SetBounds(24,253,550,38);download.Enabled=!Offline;
            var extract=Action("Extract downloaded game + Lumen",delegate {},true);
            extract.AutoSize=false;extract.SetBounds(24,299,550,38);
            var existing=Action("Add Lumen to an existing MWIII folder",delegate {});
            existing.AutoSize=false;existing.SetBounds(24,345,550,38);
            bool linked=false;
            var link=Action("Link existing MWIII folder (no installation)",delegate {LinkExistingMwiii(game,dialog);if(CatalogReady(game)){linked=true;dialog.DialogResult=DialogResult.OK;}});
            link.AutoSize=false;link.SetBounds(24,391,550,38);
            var status=Copy("Choose a completed game download or your existing game folder.",9,Ink);
            status.AutoSize=false;status.SetBounds(24,438,550,22);
            var meter=new ProgressBar {Style=ProgressBarStyle.Continuous};meter.SetBounds(24,466,550,13);
            bool busy=false;
            System.Action<bool> install=async delegate(bool fullGame) {
                if(busy)return;
                string archive=null,folder;
                if(fullGame)using(var picker=new OpenFileDialog {Title="Select the completed Modern Warfare III 1.21.rar download",Filter="MWIII game archive (*.rar)|*.rar",CheckFileExists=true}) {
                    if(picker.ShowDialog(dialog)!=DialogResult.OK)return;archive=picker.FileName;
                }
                using(var picker=new FolderBrowserDialog {Description=fullGame?"Choose the destination MWIII game folder (not the drive root).":"Select the existing MWIII root containing cod23-cod.exe",ShowNewFolderButton=fullGame,SelectedPath=CatalogFolder(game)}) {
                    if(picker.ShowDialog(dialog)!=DialogResult.OK)return;folder=picker.SelectedPath;
                }
                if(Path.GetFullPath(folder).TrimEnd('\\').Equals(Path.GetPathRoot(folder).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)) {Error("Choose a dedicated game folder, not a drive root.",null);return;}
                var token=cancel.Token;
                try {
                    busy=true;download.Enabled=extract.Enabled=existing.Enabled=link.Enabled=false;
                    meter.Style=ProgressBarStyle.Marquee;status.Text="Preparing the supplied Lumen package...";
                    string cache=Path.Combine(Folder,"downloads","mwiii");Directory.CreateDirectory(cache);
                    string client=Path.Combine(cache,"client-"+Guid.NewGuid().ToString("N")+".rar");
                    try {
                        using(var input=LauncherContent.Open(MwiiiArchives.ClientResource))using(var output=File.Create(client))input.CopyTo(output);
                        var progress=new Progress<BlackOpsIIInstaller.InstallProgress>(value=>{if(!dialog.IsDisposed)status.Text=value.Path;});
                        await MwiiiArchives.Install(folder,archive,client,progress,token);
                        if(dialog.IsDisposed)return;
                        StoreGamePlacement(game,folder,0);linked=true;meter.Style=ProgressBarStyle.Continuous;meter.Value=100;
                        status.Text="Files installed. Close setup to use Play. Multiplayer is not verified.";
                        WriteLog("MWIII game/client archive extraction completed. No game or startup script was executed.");
                    } finally {if(File.Exists(client))File.Delete(client);}
                } catch(OperationCanceledException) {if(!dialog.IsDisposed)status.Text="Extraction cancelled. Retry to finish; existing-file backups are retained.";}
                catch(Exception ex) {WriteLog("MWIII archive setup failed: "+ex.Message);if(!dialog.IsDisposed){status.Text="Installation incomplete. "+ex.Message;Error("MWIII archive setup failed.",ex);}}
                finally {busy=false;if(!dialog.IsDisposed){meter.Style=ProgressBarStyle.Continuous;download.Enabled=!Offline;extract.Enabled=existing.Enabled=link.Enabled=true;}}
            };
            extract.Click+=delegate {install(true);};existing.Click+=delegate {install(false);};
            dialog.FormClosing+=delegate {cancel.Cancel();};
            dialog.Controls.AddRange(new Control[]{note,download,extract,existing,link,status,meter});dialog.ShowDialog(this);
            if(linked && !IsDisposed)ShowPage();
        }
    }
}
