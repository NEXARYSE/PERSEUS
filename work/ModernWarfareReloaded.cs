using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
static class ModernWarfareReloaded {
    internal const string LauncherVersion="1.3.5.0";
    internal const string LauncherHash="04181F3AAE1BB984E220FA64C1AE7BE43D7C61D4BD42BB3323DE43ECC1DC9A8F";
    internal const string OriginalLauncherHash="3BD777AC3E88790E73CE2A293C74A9738F6FE1C153E9A47AE8B907B269190F18";
    internal const string RuntimeHash="4250A68A79039C76359F3849C4DA1F818C27C2CFB6DDBBBF3EF3838704D07C05";
    internal const string GameExecutable="game_dx12_ship_replay.exe";
    internal static string ClientRoot {get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","clients","cod-reloaded-mw2019");}}
    internal static string ClientPath {get {return Path.Combine(ClientRoot,"Cod Reloaded.exe");}}
    internal static void ValidateGame(string folder) {
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,GameExecutable)))throw new IOException("Select the MW2019 installation supported by CoD Reloaded, containing "+GameExecutable+".");
    }
    internal static bool Ready(string folder) {
        try {ValidateGame(folder);return !File.Exists(Path.Combine(folder,ModernWarfareInstaller.PendingFile)) && File.Exists(ClientPath) && File.Exists(Path.Combine(ClientRoot,"XInput9_1_0.dll"));}
        catch(IOException){return false;}catch(ArgumentException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    static string Digest(string path) {using(var file=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");}
    static void Deploy(string root,string name,string resource,long size,string hash) {
        string target=XDefiantInstaller.SafePath(root,name);
        if(File.Exists(target)) {
            string current=Digest(target);
            bool knownOlder=name=="Cod Reloaded.exe" ? new[] {OriginalLauncherHash,"8C253D1393DA20AB93E4049D932AD3B7500BAACB9213D87264A9E9AF85EA8AAA","1EFF8578C7A8668277E39740FFB8FBD79EB9F2B3F47DE371EE1B88639271846D","883787E29577014CEDA6186886FDD79CB9163C7C38DD808F05D57E9AF55FC0E9","3C8CA4146DD1147166EAF85A0D100118E02CBF761945C01E941DA23423062D54","D21FF11AC40E717BE213ED3F116D89B4F4A2549234A0B091CF480E4551D97A05","E6329639E56451CFD2B7081514CD221697F65A6452D04BB520A8EEC78BA9E1C4","59CA569E6928C2BDF827D524293C0365D1193D9AC5E7CE970A5C073071AF2712","4BD5BE57C6EB9EEC30DD4181875EB996C988B43A9288F71730BECA2B204DCE89","1ED623C435527FB323A4D3C4A1D1DA6BB41201E90627D2AED569F3CFB39C40E4","DDECCD65336C12637F073D3CE806DB6FE020A38EC16B15751FFD020069269FF4","E4AC525E5A7356C37082E8028290D7C9B46074B38D7E6D2F5A04A8BB53C6EDA1"}.Contains(current) : name=="XInput9_1_0.dll" && (current=="3843CCF4C1D526532659CD980D45F6D5D7027C25A0B6D5746657C3D6210175CD" || current=="75897D7412D1C3F7D697654B2DDA2CC0F0DDF3C6627497C0F2C088A579CC4C71");
            if(name=="XInput9_1_0.dll" && new[] {"AD5B50E390545E48DEB251F1648704304D88236FA9F77EF903278C1131411A1A","A082C992A60C1C749531BF7C9F491AADDEAEFB145EFEB7D4006C3CAD97D2211A"}.Contains(current))knownOlder=true;
            Version installed;
            if(name=="Cod Reloaded.exe" && Version.TryParse(FileVersionInfo.GetVersionInfo(target).FileVersion,out installed) && installed<new Version(LauncherVersion)) knownOlder=true;
            if(current==hash || !knownOlder)return;
        }
        string temp=XDefiantInstaller.SafePath(root,name+"."+Guid.NewGuid().ToString("N")+".tmp");
        try {
            using(var input=LauncherContent.Open(resource))using(var output=File.Create(temp)) {
                if(input==null)throw new IOException("CoD Reloaded package missing.");input.CopyTo(output);
            }
            if(new FileInfo(temp).Length!=size || Digest(temp)!=hash)throw new InvalidDataException("CoD Reloaded package verification failed.");
            if(File.Exists(target))File.Replace(temp,target,target+".before-perseus-"+Guid.NewGuid().ToString("N"));else File.Move(temp,target);
        }finally {if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string Prepare(string folder) {return PrepareAt(folder,ClientRoot);}
    internal static string PrepareAt(string folder,string root) {
        folder=Path.GetFullPath(folder);
        if(folder.IndexOfAny(new[] {'\r','\n'})>=0)throw new ArgumentException("Invalid game folder.");
        XDefiantInstaller.SafePath(root,"Cod Reloaded.exe");Directory.CreateDirectory(root);
        using(var gate=new FileStream(XDefiantInstaller.SafePath(root,"setup.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            Deploy(root,"Cod Reloaded.exe","mw2019.CodReloaded.exe",603648,LauncherHash);
            // A newer/unknown native launcher owns its runtime. Never downgrade
            // that pair while preparing the folder configuration.
            if(Digest(Path.Combine(root,"Cod Reloaded.exe"))==LauncherHash)
                Deploy(root,"XInput9_1_0.dll","mw2019.XInput9_1_0.dll",26068480,RuntimeHash);
            string config=XDefiantInstaller.SafePath(root,"config.txt");
            var lines=File.Exists(config)?File.ReadAllLines(config).ToList():new List<string>();
            lines.RemoveAll(line=>String.Equals(line.Split(new[] {'='},2)[0].Trim(),"mw2019_folder",StringComparison.OrdinalIgnoreCase));
            lines.Add("mw2019_folder="+folder);
            string text=String.Join(Environment.NewLine,lines)+Environment.NewLine;
            if(!File.Exists(config) || File.ReadAllText(config)!=text) {
                string temp=XDefiantInstaller.SafePath(root,"config."+Guid.NewGuid().ToString("N")+".tmp");
                File.WriteAllText(temp,text,new UTF8Encoding(false));
                if(File.Exists(config))File.Replace(temp,config,config+".before-perseus-"+Guid.NewGuid().ToString("N"));else File.Move(temp,config);
            }
        }
        return Path.Combine(root,"Cod Reloaded.exe");
    }
    internal static ProcessStartInfo StartInfo(string folder) {
        return StartInfoAt(folder,ClientRoot);
    }
    internal static ProcessStartInfo StartInfoAt(string folder,string root) {
        ValidateGame(folder);string client=PrepareAt(folder,root);
        return new ProcessStartInfo(client,"--mw2019") {WorkingDirectory=Path.GetDirectoryName(client),UseShellExecute=true};
    }
}
partial class Launcher {
    void ShowModernWarfareSetup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup Modern Warfare (2019)",520,350)) {
            var choices=new List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link an MW2019 folder supported by CoD Reloaded.",66,true,choices);choices.Add(existing);existing.Checked=true;
            var install=CatalogChoice(dialog,"Download the game","Download and install Modern Warfare (2019) through PERSEUS.",142,!Offline,choices);choices.Add(install);
            var note=Copy("PERSEUS installs the game and sets up CoD Reloaded. Play opens its Modern Warfare page. Enter your own access key there when requested.",9,Muted);note.AutoSize=false;note.SetBounds(24,218,470,55);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK)return;download=install.Checked;
        }
        using(var picker=new FolderBrowserDialog {Description=download?"Choose the Modern Warfare (2019) installation folder.":"Select MW2019 containing "+ModernWarfareReloaded.GameExecutable,SelectedPath=CatalogFolder(game),ShowNewFolderButton=download}) {
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            try {
                string folder=picker.SelectedPath;
                if(download) {
                    if(String.Equals(folder.TrimEnd(Path.DirectorySeparatorChar),Path.GetPathRoot(folder).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))folder=Path.Combine(folder,"MW2019");
                    StartCatalogDownload(game,folder,new string[0]);return;
                }
                ModernWarfareReloaded.ValidateGame(folder);
                string client=ModernWarfareReloaded.Prepare(folder);StoreGamePlacement(game,folder,0);ShowPage();
                Process.Start(new ProcessStartInfo(client,"--mw2019") {WorkingDirectory=Path.GetDirectoryName(client),UseShellExecute=true});
            }catch(Exception ex){Error("Could not set up Modern Warfare (2019).",ex);}
        }
    }
    void StartModernWarfareReloaded(CatalogGame game) {
        try {var start=ModernWarfareReloaded.StartInfo(CatalogFolder(game));Process.Start(start);}
        catch(Exception ex){Error("Could not open CoD Reloaded for Modern Warfare (2019).",ex);}
    }
}
