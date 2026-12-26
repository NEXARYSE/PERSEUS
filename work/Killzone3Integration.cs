using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Imports a user-provided game; no game, firmware or account credentials are bundled.
static class Killzone3Setup {
    public sealed class Link { public string Emulator, Game, TitleId; }
    const string LinkName = ".perseus-killzone3.json";
    public static Link Read(string folder) {
        try { return new JavaScriptSerializer().Deserialize<Link>(File.ReadAllText(Path.Combine(folder,LinkName))); }
        catch { return null; }
    }
    public static bool Ready(string folder) {
        var link=Read(folder);
        return link != null && link.TitleId=="BCUS98234" && File.Exists(link.Emulator) &&
            (File.Exists(link.Game) || File.Exists(Path.Combine(link.Game,"PS3_GAME/USRDIR/EBOOT.BIN"))) &&
            File.Exists(Path.Combine(Path.GetDirectoryName(link.Emulator),"config/custom_configs/config_BCUS98234.yml"));
    }
    public static string Quote(string value) { return "\""+value.Replace("\\","/").Replace("\"","\\\"")+"\""; }
    static void WriteBackedUp(string path,string text) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(File.Exists(path) && File.ReadAllText(path)==text) return;
        if(File.Exists(path)) File.Copy(path,path+".perseus-backup-"+Guid.NewGuid().ToString("N"));
        string temp=path+".perseus-"+Guid.NewGuid().ToString("N");
        File.WriteAllText(temp,text,new UTF8Encoding(false));
        if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
    }
    public static string SetScan(string text) {
        var pattern=new Regex(@"(?m)^  Use recursive scan: (?:true|false)\r?$");
        if(pattern.Matches(text).Count!=1) throw new InvalidDataException("RPCS3's recursive scan setting is missing or ambiguous. Open RPCS3 once to create its configuration.");
        return pattern.Replace(text,"  Use recursive scan: true");
    }
    public static string Register(string text,string game) {
        // RPCS3 games.yml is a map from title IDs to single path scalars.
        if(String.IsNullOrWhiteSpace(text) || text.Trim()=="{}") text="";
        var pattern=new Regex(@"(?m)^(?:BCUS98234|'BCUS98234'|""BCUS98234""):.*(?:\r?\n|$)");
        if(pattern.Matches(text).Count>1) throw new InvalidDataException("Duplicate Killzone entries in RPCS3's library.");
        string entry="BCUS98234: "+Quote(game)+"\n";
        return pattern.IsMatch(text) ? pattern.Replace(text,m=>entry) : text.TrimEnd()+ (text.Length==0 ? "" : "\n")+entry;
    }
    public static string Set(string text,string section,string key,string value) {
        var block=new Regex(@"(?m)^"+Regex.Escape(section)+@":\r?\n(?:(?:[ \t].*|)\r?\n?)*");
        var match=block.Match(text);
        var setting=new Regex(@"(?m)^  "+Regex.Escape(key)+@":[^\r\n]*");
        if(!match.Success || setting.Matches(match.Value).Count!=1) throw new InvalidDataException("Unsupported RPCS3 configuration: "+section+" / "+key);
        return text.Substring(0,match.Index)+setting.Replace(match.Value,"  "+key+": "+value)+text.Substring(match.Index+match.Length);
    }
    public static void Configure(string folder,Link link) {
        if(Process.GetProcessesByName("rpcs3").Length!=0) throw new IOException("Close RPCS3 before linking Killzone 3 so it cannot overwrite its settings.");
        if(!String.Equals(Path.GetFileName(link.Emulator),"rpcs3.exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(link.Emulator)) throw new InvalidDataException("Select rpcs3.exe.");
        string root=Path.GetDirectoryName(link.Emulator), config=Path.Combine(root,"config/config.yml");
        if(!File.Exists(Path.Combine(root,"dev_flash/vsh/module/vsh.self"))) throw new InvalidDataException("Install Sony's PS3 firmware in RPCS3 first, then return to Setup.");
        if(TitleId(link.Game)!="BCUS98234") throw new InvalidDataException("This setup currently supports Killzone 3 BCUS98234. Select its game folder or ISO.");
        link.TitleId="BCUS98234";
        string global=SetScan(File.ReadAllText(config));
        string custom=Path.Combine(root,"config/custom_configs/config_BCUS98234.yml");
        string gameConfig=SetScan(File.Exists(custom)?File.ReadAllText(custom):global);
        gameConfig=Set(gameConfig,"Net","Internet enabled","Connected");
        gameConfig=Set(gameConfig,"Net","PSN status","RPCN");
        gameConfig=Set(gameConfig,"Net","DNS address","67.222.156.250");
        gameConfig=Set(gameConfig,"Net","IP swap list","\"\"");
        string games=Path.Combine(root,"config/games.yml");
        string registered=Register(File.Exists(games)?File.ReadAllText(games):"",link.Game);
        // Validate everything before the first write; preserve other titles and RPCN credentials.
        WriteBackedUp(config,global); WriteBackedUp(custom,gameConfig); WriteBackedUp(games,registered);
        WriteBackedUp(Path.Combine(folder,LinkName),new JavaScriptSerializer().Serialize(link));
    }
    static byte[] ReadAt(Stream stream,long offset,int size) {
        if(size<0 || size>4*1024*1024 || offset<0 || offset+size>stream.Length) throw new InvalidDataException("Invalid game metadata range.");
        var bytes=new byte[size]; stream.Position=offset;
        for(int read=0;read<size;) { int count=stream.Read(bytes,read,size-read); if(count==0) throw new EndOfStreamException(); read+=count; }
        return bytes;
    }
    public static string TitleId(string game) {
        byte[] sfo;
        if(Directory.Exists(game)) sfo=File.ReadAllBytes(Path.Combine(game,"PS3_GAME/PARAM.SFO"));
        else {
            using(var stream=File.OpenRead(game)) {
                var pvd=ReadAt(stream,16*2048,2048);
                if(pvd[0]!=1 || Encoding.ASCII.GetString(pvd,1,5)!="CD001") throw new InvalidDataException("Select a supported ISO or extracted game folder.");
                long sector=BitConverter.ToUInt32(pvd,158); int length=(int)BitConverter.ToUInt32(pvd,166);
                foreach(string part in new[]{"PS3_GAME","PARAM.SFO"}) {
                    var directory=ReadAt(stream,sector*2048,length); bool found=false;
                    for(int pos=0;pos<directory.Length;) {
                        int size=directory[pos]; if(size==0) {pos=((pos/2048)+1)*2048; continue;}
                        if(size<34 || pos+size>directory.Length || directory[pos+32]>size-33) throw new InvalidDataException("Invalid ISO directory.");
                        string name=Encoding.ASCII.GetString(directory,pos+33,directory[pos+32]).Split(';')[0];
                        if(name==part) {sector=BitConverter.ToUInt32(directory,pos+2); length=(int)BitConverter.ToUInt32(directory,pos+10); found=true; break;} pos+=size;
                    }
                    if(!found) throw new InvalidDataException("Killzone metadata was not found in the ISO.");
                }
                sfo=ReadAt(stream,sector*2048,length);
            }
        }
        if(sfo.Length<20 || BitConverter.ToUInt32(sfo,0)!=0x46535000) throw new InvalidDataException("Invalid PARAM.SFO.");
        int keys=(int)BitConverter.ToUInt32(sfo,8), values=(int)BitConverter.ToUInt32(sfo,12), count=(int)BitConverter.ToUInt32(sfo,16);
        if(count<0 || count>(sfo.Length-20)/16) throw new InvalidDataException("Invalid SFO entries.");
        for(int i=0;i<count;i++) {
            int entry=20+i*16, key=keys+BitConverter.ToUInt16(sfo,entry), end=Array.IndexOf(sfo,(byte)0,key);
            if(end<key) throw new InvalidDataException("Invalid SFO key.");
            if(Encoding.UTF8.GetString(sfo,key,end-key)=="TITLE_ID") return Encoding.UTF8.GetString(sfo,values+(int)BitConverter.ToUInt32(sfo,entry+12),(int)BitConverter.ToUInt32(sfo,entry+4)).TrimEnd('\0');
        }
        throw new InvalidDataException("Missing game title ID.");
    }
}

partial class Launcher {
    string KillzoneDownloadEmulator;
    void ShowKillzone3Setup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup Killzone 3",520,292)) {
            var options=new System.Collections.Generic.List<RadioButton>();
            var existing=CatalogChoice(dialog,"I already have the game installed","Link your Killzone 3 BCUS98234 ISO or game folder.",66,true,options); options.Add(existing); existing.Checked=true;
            var downloadOption=CatalogChoice(dialog,"Download the game","Download and install through PERSEUS.",142,!Offline && CatalogDownload==null,options); options.Add(downloadOption);
            CatalogDialogButtons(dialog,"Continue"); if(dialog.ShowDialog(this)!=DialogResult.OK) return;
            download=downloadOption.Checked;
        }
        try {
            if(download) {
                using(var picker=new OpenFileDialog {Title="Select RPCS3 with PS3 firmware installed",Filter="RPCS3|rpcs3.exe",CheckFileExists=true}) {
                    if(picker.ShowDialog(this)!=DialogResult.OK) return; KillzoneDownloadEmulator=picker.FileName;
                }
                if(Process.GetProcessesByName("rpcs3").Length!=0) throw new IOException("Close RPCS3 before installing Killzone 3.");
                if(!File.Exists(Path.Combine(Path.GetDirectoryName(KillzoneDownloadEmulator),"dev_flash/vsh/module/vsh.self"))) throw new IOException("Install PS3 firmware in RPCS3 first.");
                ShowCatalogInstallOptions(game); return;
            }
            string path;
            using(var picker=new OpenFileDialog {Title="Select Killzone 3 ISO, or PARAM.SFO inside PS3_GAME",Filter="Killzone game|*.iso;PARAM.SFO",CheckFileExists=true}) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return; path=picker.FileName;
            }
            if(String.Equals(Path.GetFileName(path),"PARAM.SFO",StringComparison.OrdinalIgnoreCase)) path=Path.GetDirectoryName(Path.GetDirectoryName(path));
            string emulator;
            using(var picker=new OpenFileDialog {Title="Select your installed RPCS3",Filter="RPCS3|rpcs3.exe",CheckFileExists=true}) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return; emulator=picker.FileName;
            }
            string folder=Directory.Exists(path)?path:Path.GetDirectoryName(path);
            Killzone3Setup.Configure(folder,new Killzone3Setup.Link {Game=path,Emulator=emulator});
            StoreGamePlacement(game,folder,0); ShowPage();
            MessageBox.Show(this,"Killzone 3 is linked and registered in RPCS3. RPCN and PS Rewired network settings are configured. Complete your personal RPCN account in RPCS3 and install the 1.14 game update if needed.","Killzone 3 setup",MessageBoxButtons.OK,MessageBoxIcon.Information);
        } catch(Exception ex) {Error("Could not set up Killzone 3.",ex);}
    }
    void StartKillzone3(CatalogGame game) {
        try {
            var link=Killzone3Setup.Read(CatalogFolder(game));
            if(!Killzone3Setup.Ready(CatalogFolder(game))) throw new IOException("Use Setup to link Killzone 3 and RPCS3 first.");
            Killzone3Setup.Configure(CatalogFolder(game),link);
            var start=new ProcessStartInfo(link.Emulator,"--config "+Killzone3Setup.Quote(Path.Combine(Path.GetDirectoryName(link.Emulator),"config/custom_configs/config_BCUS98234.yml"))+" "+Killzone3Setup.Quote(link.Game)) {WorkingDirectory=Path.GetDirectoryName(link.Emulator),UseShellExecute=true};
            Process.Start(start);
        } catch(Exception ex) {Error("Could not launch Killzone 3.",ex);}
    }
}
