using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class CommunityClientInstaller {
    internal sealed class Client {
        public string Id,Name,Executable,RequiredFolder,Runtime,Url,Hash,Hash16,Prefix,Guide;
        public long Size;
    }
    static readonly string CacheBase=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","downloads","community-clients");
    static readonly Dictionary<string,Tuple<long,bool>> RomeRuntimeChecks=new Dictionary<string,Tuple<long,bool>>(StringComparer.OrdinalIgnoreCase);
    static bool IsRomeRuntime(string file) {
        var info=new FileInfo(file);if(info.Length!=1122304)return false;
        lock(RomeRuntimeChecks) {
            Tuple<long,bool> prior;if(RomeRuntimeChecks.TryGetValue(file,out prior) && prior.Item1==info.LastWriteTimeUtc.Ticks)return prior.Item2;
            bool valid=LauncherContent.FileHash(file).Equals("8E5000B6A70171C4DFD0A11D8B8C91D0027CD3D77D361223AAD4B1B8A522451A",StringComparison.OrdinalIgnoreCase);
            RomeRuntimeChecks[file]=Tuple.Create(info.LastWriteTimeUtc.Ticks,valid);return valid;
        }
    }
    internal static Client Get(string id) {
        if(id=="bfbc2")return new Client{Id=id,Name="Project Rome",Executable="BFBC2Game.exe",RequiredFolder="Dist",Runtime="dinput8.dll",Url="https://veniceunleashed.net/files/rome.zip",Hash="89C62FD6B7A7756958FCD8CB3325DFC942448FDEA7CAD72E429E436CDDD1F088",Hash16="F3587579994B2B62",Size=539682,Prefix="",Guide="https://veniceunleashed.net/project-rome"};
        if(id=="halo2")return new Client{Id=id,Name="Project Cartographer",Executable="halo2.exe",RequiredFolder="maps",Runtime="xlive.dll",Url="https://www.h2maps.net/Cartographer/Installer/manual_update/cartographer_manual_update.zip",Hash="BEB7C40DF1CCEFB15172ED19949CE50020A69F9F00A431E163B4701F3E5B2C1D",Hash16="7E802E3AEB533C63",Size=158853511,Prefix="cartographer_manual_update/",Guide="https://cartographer.online/"};
        throw new ArgumentException("Unsupported community client.");
    }
    internal static void ValidateGame(string id,string folder) {
        var client=Get(id);
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,client.Executable)) || !Directory.Exists(Path.Combine(folder,client.RequiredFolder)))throw new IOException("Select the completed "+(id=="halo2"?"Halo 2 for Windows Vista":"Battlefield: Bad Company 2")+" installation containing "+client.Executable+" and "+client.RequiredFolder+".");
        ModCatalogInstaller.CheckPath(Path.Combine(folder,client.Executable));
    }
    internal static bool Ready(string id,string folder) {
        try {ValidateGame(id,folder);string file=ModCatalogInstaller.At(folder,Get(id).Runtime);return !File.Exists(ModCatalogInstaller.At(folder,".perseus-community/"+id+"/installing")) && File.Exists(file) && new FileInfo(file).Length>1024 && (id=="bfbc2"?IsRomeRuntime(file):File.Exists(ModCatalogInstaller.At(folder,"mods/maps/carto_shared.map")));}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    static void EnsureStopped(Client client) {
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(client.Executable)))using(process)if(!process.HasExited)throw new IOException("Close the game before installing or repairing "+client.Name+".");
    }
    internal static ProcessStartInfo StartInfo(string id,string folder) {
        if(!Ready(id,folder))throw new IOException("Set up "+Get(id).Name+" first.");
        return new ProcessStartInfo(Path.Combine(Path.GetFullPath(folder),Get(id).Executable)){WorkingDirectory=Path.GetFullPath(folder),UseShellExecute=true};
    }
    internal static bool AllowedFile(string id,string relative) {
        ModCatalogInstaller.Relative(relative);
        if(id=="bfbc2")return relative=="dinput8.dll";
        if(id!="halo2")return false;
        return new[]{"xlive.dll","xinput9_1_0.dll","commands.txt","README.txt","halo2.VisualElementsManifest.xml","startup.VisualElementsManifest.xml"}.Contains(relative,StringComparer.OrdinalIgnoreCase) || new[]{"icons/","maps/","mods/","sounds/"}.Any(prefix=>relative.StartsWith(prefix,StringComparison.Ordinal)) && !Regex.IsMatch(relative,@"\.(?:exe|bat|cmd|ps1|vbs|js|lnk)\z",RegexOptions.IgnoreCase);
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,Client client,long bytes,string text,double fraction) {if(progress!=null)progress.Report(new BlackOpsIIInstaller.InstallProgress(bytes,client.Size,bytes,0,1,text,fraction));}
    internal static async Task Install(string id,string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        var client=Get(id);ValidateGame(id,folder);EnsureStopped(client);
        string cache=ModCatalogInstaller.At(CacheBase,id+"/package.zip");Directory.CreateDirectory(Path.GetDirectoryName(cache));
        using(var lease=new FileStream(ModCatalogInstaller.At(CacheBase,id+"/download.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            await ModTransfer.Download(new ModCatalogInstaller.Blob{Hash=client.Hash16,Size=client.Size,Links=new[]{client.Url}},cache,id,"client",(bytes,text)=>Report(progress,client,bytes,"Downloading "+client.Name,.8*bytes/client.Size),token).ConfigureAwait(false);
            await Task.Run(()=>InstallArchive(id,folder,cache,progress,token),token).ConfigureAwait(false);
        }
    }
    internal static void InstallArchive(string id,string folder,string package,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        var client=Get(id);ValidateGame(id,folder);EnsureStopped(client);
        if(new FileInfo(package).Length!=client.Size || !LauncherContent.FileHash(package).Equals(client.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(client.Name+" package changed or failed verification. Update PERSEUS before retrying.");
        using(var zip=ZipFile.OpenRead(package)) {
            var entries=zip.Entries.Where(entry=>!entry.FullName.EndsWith("/",StringComparison.Ordinal)).ToArray();
            if(entries.Length<1 || entries.Length>10000 || entries.Sum(entry=>entry.Length)>2L*1024*1024*1024 || entries.Any(entry=>!entry.FullName.StartsWith(client.Prefix,StringComparison.Ordinal) || !AllowedFile(id,entry.FullName.Substring(client.Prefix.Length))) || !entries.Any(entry=>entry.FullName==client.Prefix+client.Runtime) || entries.Select(entry=>entry.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=entries.Length)throw new InvalidDataException("Unexpected "+client.Name+" ZIP inventory.");
            string root=ModCatalogInstaller.At(folder,".perseus-community/"+id+"/install.lock");Directory.CreateDirectory(Path.GetDirectoryName(root));
            using(var lease=new FileStream(root,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                token.ThrowIfCancellationRequested();string marker=ModCatalogInstaller.At(folder,".perseus-community/"+id+"/installing");File.WriteAllText(marker,client.Hash);
                string backupId=Guid.NewGuid().ToString("N");int done=0;
                foreach(var entry in entries) {
                    token.ThrowIfCancellationRequested();string relative=entry.FullName.Substring(client.Prefix.Length),target=ModCatalogInstaller.At(folder,relative),stage=ModCatalogInstaller.At(folder,relative+".perseus-part");Directory.CreateDirectory(Path.GetDirectoryName(target));
                    try {
                        using(var input=entry.Open())using(var output=File.Create(stage)){var bytes=new byte[131072];int count;while((count=input.Read(bytes,0,bytes.Length))>0){token.ThrowIfCancellationRequested();output.Write(bytes,0,count);}}
                        if(new FileInfo(stage).Length!=entry.Length)throw new IOException("Incomplete client file.");
                        string hash=LauncherContent.FileHash(stage);if(File.Exists(target) && LauncherContent.FileHash(target)==hash)continue;
                        if(File.Exists(target)){string backup=ModCatalogInstaller.At(folder,".perseus-community/"+id+"/backups/"+backupId+"/"+relative);Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(target,backup,false);File.Replace(stage,target,null);}else File.Move(stage,target);
                        if(LauncherContent.FileHash(target)!=hash)throw new IOException("Client copy verification failed.");
                    }finally{if(File.Exists(stage))File.Delete(stage);done++;Report(progress,client,client.Size,"Installing "+client.Name+" · "+relative,.8+.2*done/entries.Length);}
                }
                File.WriteAllText(ModCatalogInstaller.At(folder,".perseus-community/"+id+"/package-sha256.txt"),client.Hash);File.Delete(marker);
                if(!Ready(id,folder))throw new IOException("The client runtime was not installed.");
            }
        }
    }
}

partial class Launcher {
    static readonly HttpClient CommunityServerHttp=new HttpClient{Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=16777216};
    readonly Dictionary<string,Tuple<long,DateTime>> CommunityClientPlayers=new Dictionary<string,Tuple<long,DateTime>>();
    async Task RefreshCommunityClientCount(string game) {
        try {var servers=game=="halo2"?await FetchCartographerServers():await FetchBflistServers(game);CommunityClientPlayers[game]=Tuple.Create(servers.Sum(server=>(long)server.Players),DateTime.UtcNow);}
        catch {CommunityClientPlayers.Remove(game);throw;}
    }
    void UpdateCommunityClientBadge(Panel card) {
        var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null)return;Tuple<long,DateTime> value;
        if(!Offline && CommunityClientPlayers.TryGetValue((string)card.Tag,out value) && DateTime.UtcNow-value.Item2<TimeSpan.FromSeconds(90)) {
            if(Equals(card.Tag,"bfbc2"))badge.SetPartialCount(value.Item1,InterfaceCulture,false);else badge.SetCount(value.Item1,InterfaceCulture);
        }else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;NavigationHints.SetToolTip(badge,null);
    }
    static List<ListedServer> ReadCartographerServers(string html) {
        var match=Regex.Match(html??"",@"<script\s+id=""server-data""\s+type=""application/json"">(.*?)</script>",RegexOptions.Singleline,TimeSpan.FromSeconds(1));
        if(!match.Success)throw new FormatException("Cartographer's public server data is unavailable.");
        var items=new JavaScriptSerializer{MaxJsonLength=8388608}.DeserializeObject(match.Groups[1].Value) as object[];if(items==null || items.Length>10000)throw new FormatException("Invalid Cartographer server data.");
        var seen=new HashSet<string>();var result=new List<ListedServer>();
        foreach(var value in items) {
            var item=ServerObject(value);string id=ServerText(item,"xuid"),slots=ServerText(item,"playerCount");int capacity,players=ModernWarfareSlotCount(item,"currentPlayers");var parts=slots.Split('/');int displayed;
            if(!Regex.IsMatch(id,@"\A[0-9]{1,20}\z") || parts.Length!=2 || !Int32.TryParse(parts[0],out displayed) || !Int32.TryParse(parts[1],out capacity) || capacity<1 || players>capacity || displayed!=players)throw new FormatException("Invalid Cartographer player slots.");
            if(seen.Add(id))result.Add(new ListedServer{Address=id,Name=ServerText(item,"serverName"),Map=ServerText(item,"map"),Mode=ServerText(item,"gametype"),GameType="CARTOGRAPHER",Players=players,Capacity=capacity,Region="",Ping=-1,Note=ServerText(item,"variant")});
        }return result;
    }
    static async Task<List<ListedServer>> FetchCartographerServers() {return ReadCartographerServers(await CommunityServerHttp.GetStringAsync("https://cartographer.online/serverlist/"));}
    static List<ListedServer> ReadBflistServers(Dictionary<string,object> root,string game) {
        var items=ServerValue(root,"servers") as object[];if(items==null)throw new FormatException("Public server list is unavailable.");var result=new List<ListedServer>();
        foreach(var value in items) {
            var item=ServerObject(value);string ip=ServerText(item,"ip");System.Net.IPAddress parsed;
            int port=ModernWarfareSlotCount(item,"port"),players=ModernWarfareSlotCount(item,"numPlayers"),capacity=ModernWarfareSlotCount(item,"maxPlayers");
            if(!System.Net.IPAddress.TryParse(ip,out parsed) || port<1 || port>65535 || capacity<1 || players>capacity)throw new FormatException("Invalid public server record.");
            string map=ServerText(item,"mapLabel");if(map.Length==0)map=ServerText(item,"map");
            result.Add(new ListedServer{Address=ip+":"+port,Name=ServerText(item,"name"),Map=map,Mode=ServerText(item,"gameType"),Region=ServerText(item,"region"),Players=players,Capacity=capacity,Ping=-1,GameType=game=="bfbc2"?"ROME":"VU"});
        }return result;
    }
    static async Task<List<ListedServer>> FetchBflistServers(string game) {
        if(game!="bfbc2" && game!="bf3")throw new ArgumentException("Unsupported bflist game.");
        string source=game=="bfbc2"?"bfbc2":"vu",cursor=null,after=null;var all=new List<ListedServer>();var markers=new HashSet<string>();
        for(int page=0;page<100;page++) {
            string url="https://api.bflist.io/v2/"+source+"/servers?perPage=100"+(cursor==null?"":"&cursor="+Uri.EscapeDataString(cursor)+"&after="+Uri.EscapeDataString(after));
            var root=ServerJson(await CommunityServerHttp.GetStringAsync(url));var servers=ReadBflistServers(root,game);all.AddRange(servers);
            object more;if(!root.TryGetValue("hasMore",out more) || !(more is bool))throw new FormatException("Server pagination is missing.");
            if(!(bool)more)return all.GroupBy(server=>server.Address).Select(group=>group.First()).ToList();
            cursor=ServerText(root,"cursor");if(servers.Count==0 || cursor.Length==0 || cursor.Length>200)throw new FormatException("Invalid server pagination.");after=servers.Last().Address;if(!markers.Add(cursor+":"+after))throw new FormatException("Repeated server page.");
        }throw new FormatException("Too many public server pages.");
    }
    static string CommunitySetupDownloadUrl(string id) {
        return id=="halo2" ? "https://www.h2maps.net/Cartographer/Installer/h2pc_installer_2.1.zip.torrent" : CommunityClientInstaller.Get(id).Guide;
    }
    void ShowCommunitySetup(CatalogGame game) {
        var client=CommunityClientInstaller.Get(game.Id);bool guide;
        using(var dialog=CatalogDialog("Setup "+game.Title+" · "+client.Name,560,366)) {
            var options=new List<RadioButton>();var existing=CatalogChoice(dialog,"I already have the game installed","Link the original PC game and install "+client.Name+".",66,true,options);options.Add(existing);existing.Checked=true;
            var help=CatalogChoice(dialog,game.Id=="halo2"?"Download the game":"Base game / installation help",game.Id=="halo2"?"Open the installer torrent. Requires a BitTorrent app.":"Open the official setup guide for an owned copy.",142,!Offline,options);options.Add(help);
            var note=Copy(game.Id=="halo2"?"For owners of Halo 2 Vista (not MCC). Download the torrent externally, extract the ZIP and run its installer. Then return to link the game. Requires update 1.00.00.11122; sign in inside the game.":"Requires Bad Company 2 R11 (795745), Visual C++ 2010 x86 and an Emulator Nexus/VU account. The base game is no longer sold; use your existing library/disc.",9,Muted);note.AutoSize=false;note.SetBounds(24,218,510,68);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK)return;guide=help.Checked;
        }
        if(guide){OpenTarget(CommunitySetupDownloadUrl(game.Id));return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select "+game.Title+" (containing "+client.Executable+")",CatalogFolder(game));if(folder==null)return;CommunityClientInstaller.ValidateGame(game.Id,folder);
            if(CommunityClientInstaller.Ready(game.Id,folder)){StoreGamePlacement(game,folder,0);ShowPage();}
            else if(Offline)Error("Connect to install "+client.Name+".",null);else StartCatalogDownload(game,folder,new string[0],true);
        }catch(Exception ex){Error("Could not set up "+game.Title+".",ex);}
    }
    void StartCommunityClient(CatalogGame game) {
        try {var start=CommunityClientInstaller.StartInfo(game.Id,CatalogFolder(game));OpenTarget(start.FileName,start.Arguments);WriteLog("Started "+CommunityClientInstaller.Get(game.Id).Name+": "+start.FileName);}
        catch(Exception ex){Error("Could not start "+game.Title+".",ex);}
    }
}
