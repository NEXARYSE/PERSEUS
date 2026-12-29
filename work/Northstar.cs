using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class NorthstarInstaller {
    internal const string DownloadGameUrl="https://www.ea.com/games/titanfall/titanfall-2";
    static readonly string CacheBase=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","downloads","northstar");
    static readonly HttpClient Metadata=new HttpClient{Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=2097152};
    internal sealed class Release {public string Version,Url,Hash;public long Size;}
    internal static Release ReadRelease(string json) {
        var data=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;object value;
        if(data==null || !data.TryGetValue("draft",out value) || !Equals(value,false) || !data.TryGetValue("prerelease",out value) || !Equals(value,false))throw new InvalidDataException("Northstar has no stable release.");
        string version=data.ContainsKey("tag_name")?data["tag_name"] as string:null;
        if(!System.Text.RegularExpressions.Regex.IsMatch(version??"",@"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))throw new InvalidDataException("Unexpected Northstar version.");
        var assets=data.ContainsKey("assets")?data["assets"] as object[]:null;
        var asset=(assets??new object[0]).OfType<Dictionary<string,object>>().SingleOrDefault(entry=>entry.ContainsKey("name") && (entry["name"] as string)=="Northstar.release."+version+".zip");
        if(asset==null || !asset.ContainsKey("digest") || !asset.ContainsKey("size") || !(asset["size"] is int || asset["size"] is long))throw new InvalidDataException("Northstar's verified package is unavailable.");
        string hash=asset["digest"] as string,url=asset.ContainsKey("browser_download_url")?asset["browser_download_url"] as string:null;
        long size=Convert.ToInt64(asset["size"]);
        if(!System.Text.RegularExpressions.Regex.IsMatch(hash??"",@"\Asha256:[a-fA-F0-9]{64}\z") || size<1 || size>512L*1024*1024 || url!="https://github.com/R2Northstar/Northstar/releases/download/"+version+"/Northstar.release."+version+".zip")throw new InvalidDataException("Invalid Northstar package metadata.");
        return new Release{Version=version,Url=url,Hash=hash.Substring(7),Size=size};
    }
    internal static void ValidateGame(string folder) {
        if(String.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder,"Titanfall2.exe")) || !Directory.Exists(Path.Combine(folder,"vpk")) || !Directory.Exists(Path.Combine(folder,"r2")))throw new IOException("Select the completed Titanfall 2 folder containing Titanfall2.exe, r2 and vpk. Install the base game using EA or Steam first.");
        ModCatalogInstaller.CheckPath(Path.Combine(folder,"Titanfall2.exe"));
    }
    internal static bool Ready(string folder) {
        try {ValidateGame(folder);return !File.Exists(Path.Combine(folder,".perseus-northstar","installing")) && new[]{"NorthstarLauncher.exe","R2Northstar/Northstar.dll","R2Northstar/mods/Northstar.Client/mod.json","R2Northstar/mods/Northstar.CustomServers/mod.json"}.All(file=>File.Exists(ModCatalogInstaller.At(folder,file)) && new FileInfo(ModCatalogInstaller.At(folder,file)).Length>0);}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static void EnsureStopped() {
        foreach(string name in new[]{"Titanfall2","NorthstarLauncher"})foreach(var process in Process.GetProcessesByName(name))using(process)if(!process.HasExited)throw new IOException("Close Titanfall 2 and Northstar before changing the client.");
    }
    internal static ProcessStartInfo StartInfo(string folder) {
        if(!Ready(folder))throw new IOException("Set up Titanfall 2 and Northstar first.");
        return new ProcessStartInfo(Path.Combine(Path.GetFullPath(folder),"NorthstarLauncher.exe")){WorkingDirectory=Path.GetFullPath(folder),UseShellExecute=true};
    }
    internal static bool AllowedFile(string path) {
        ModCatalogInstaller.Relative(path);
        return path=="NorthstarLauncher.exe" || path=="NorthstarLauncher.pdb" || path=="r2ds.bat" ||
            path.StartsWith("bin/x64_retail/",StringComparison.Ordinal) || path.StartsWith("bin/x64_dedi/",StringComparison.Ordinal) ||
            (path.StartsWith("R2Northstar/",StringComparison.Ordinal) && !new[]{"R2Northstar/logs/","R2Northstar/save_data/","R2Northstar/profiles/"}.Any(prefix=>path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) &&
            !new[]{"R2Northstar/enabledmods.json","R2Northstar/ns_startup_args.txt"}.Contains(path,StringComparer.OrdinalIgnoreCase));
    }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,long received,long total,string message,double fraction) {
        if(progress!=null)progress.Report(new BlackOpsIIInstaller.InstallProgress(received,total,received,0,1,message,fraction));
    }
    internal static async Task Install(string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(folder);EnsureStopped();Report(progress,0,0,"Checking the official Northstar release",0);
        string json;
        using(var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/R2Northstar/Northstar/releases/latest")) {
            request.Headers.UserAgent.ParseAdd("PERSEUS/"+LauncherBuild.Version);
            using(var reply=await Metadata.SendAsync(request,token).ConfigureAwait(false)){reply.EnsureSuccessStatusCode();json=await reply.Content.ReadAsStringAsync().ConfigureAwait(false);}
        }
        var release=ReadRelease(json);string cache=Path.Combine(CacheBase,release.Version);
        Directory.CreateDirectory(cache);string package=ModCatalogInstaller.At(cache,"Northstar.zip");
        using(var lease=new FileStream(ModCatalogInstaller.At(cache,"download.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(!File.Exists(package) || new FileInfo(package).Length!=release.Size || !LauncherContent.FileHash(package).Equals(release.Hash,StringComparison.OrdinalIgnoreCase)) {
                string partial=ModCatalogInstaller.At(cache,"Northstar.zip.part");
                using(var output=new FileStream(partial,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,131072,true)) {
                    if(output.Length>release.Size)output.SetLength(0);long have=output.Length;
                    if(have<release.Size)using(var response=await ModTransfer.Request(new Uri(release.Url),HttpMethod.Get,have>0?(long?)have:null,token).ConfigureAwait(false)) {
                        if(response.StatusCode==HttpStatusCode.PartialContent) {var range=response.Content.Headers.ContentRange;if(range==null || range.From!=have || range.To!=release.Size-1 || range.Length!=release.Size)throw new IOException("Invalid Northstar resume response.");}
                        else if(response.StatusCode==HttpStatusCode.OK){output.SetLength(0);have=0;}else throw new IOException("Invalid Northstar download response.");
                        output.Position=have;
                        using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) {
                            var bytes=new byte[131072];int count;
                            while(true) {
                                using(var idle=CancellationTokenSource.CreateLinkedTokenSource(token)){idle.CancelAfter(TimeSpan.FromSeconds(90));count=await input.ReadAsync(bytes,0,bytes.Length,idle.Token).ConfigureAwait(false);}
                                if(count==0)break;if(have+count>release.Size)throw new IOException("Oversized Northstar package.");
                                await output.WriteAsync(bytes,0,count,token).ConfigureAwait(false);have+=count;Report(progress,have,release.Size,"Downloading Northstar "+release.Version,.8*have/release.Size);
                            }
                        }
                    }
                }
                if(new FileInfo(partial).Length!=release.Size)throw new IOException("Northstar download stopped early. Downloaded bytes are retained for Resume or Retry.");
                if(!LauncherContent.FileHash(partial).Equals(release.Hash,StringComparison.OrdinalIgnoreCase)){File.Delete(partial);throw new IOException("Northstar package verification failed. Retry the download.");}
                if(File.Exists(package))File.Replace(partial,package,null);else File.Move(partial,package);
            }
            await Task.Run(()=>InstallArchive(folder,package,release,progress,token),token).ConfigureAwait(false);
        }
    }
    internal static void InstallArchive(string folder,string package,Release release,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(folder);EnsureStopped();
        if(new FileInfo(package).Length!=release.Size || !LauncherContent.FileHash(package).Equals(release.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Northstar package verification failed.");
        using(var zip=ZipFile.OpenRead(package)) {
            var entries=zip.Entries.Where(entry=>!entry.FullName.EndsWith("/",StringComparison.Ordinal)).ToArray();
            if(entries.Length<1 || entries.Length>10000 || entries.Sum(entry=>entry.Length)>1024L*1024*1024 || entries.Any(entry=>entry.Length>512L*1024*1024 || !AllowedFile(entry.FullName)) || entries.Select(entry=>entry.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=entries.Length || new[]{"NorthstarLauncher.exe","R2Northstar/Northstar.dll","R2Northstar/mods/Northstar.Client/mod.json","R2Northstar/mods/Northstar.CustomServers/mod.json"}.Any(required=>!entries.Any(entry=>entry.FullName==required && entry.Length>0)))throw new InvalidDataException("Unexpected Northstar ZIP inventory.");
            string managed=ModCatalogInstaller.At(folder,".perseus-northstar/install.lock");Directory.CreateDirectory(Path.GetDirectoryName(managed));
            using(var lease=new FileStream(managed,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                token.ThrowIfCancellationRequested();string marker=ModCatalogInstaller.At(folder,".perseus-northstar/installing");File.WriteAllText(marker,release.Version);
                string backupId=DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N");int done=0;
                foreach(var entry in entries) {
                    token.ThrowIfCancellationRequested();string target=ModCatalogInstaller.At(folder,entry.FullName),stage=ModCatalogInstaller.At(folder,entry.FullName+".perseus-northstar-part");Directory.CreateDirectory(Path.GetDirectoryName(target));
                    try {
                        using(var input=entry.Open())using(var output=File.Create(stage)){var bytes=new byte[131072];int count;while((count=input.Read(bytes,0,bytes.Length))>0){token.ThrowIfCancellationRequested();output.Write(bytes,0,count);}}
                        if(new FileInfo(stage).Length!=entry.Length)throw new IOException("Incomplete Northstar file.");
                        string hash=LauncherContent.FileHash(stage);
                        if(File.Exists(target) && LauncherContent.FileHash(target)==hash)continue;
                        if(File.Exists(target)){string backup=ModCatalogInstaller.At(folder,".perseus-northstar/backups/"+backupId+"/"+entry.FullName);Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(target,backup,false);File.Replace(stage,target,null);}else File.Move(stage,target);
                        if(LauncherContent.FileHash(target)!=hash)throw new IOException("Northstar file copy failed verification.");
                    }finally{if(File.Exists(stage))File.Delete(stage);done++;Report(progress,release.Size,release.Size,"Installing Northstar · "+entry.FullName,.8+.2*done/entries.Length);}
                }
                File.WriteAllText(ModCatalogInstaller.At(folder,".perseus-northstar/version.txt"),release.Version+Environment.NewLine+release.Hash);File.Delete(marker);
                if(!Ready(folder))throw new IOException("Northstar's required client files are missing.");
                Report(progress,release.Size,release.Size,"Northstar "+release.Version+" ready",1);
            }
        }
    }
}

partial class Launcher {
    static readonly HttpClient NorthstarHttp=new HttpClient{Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=8388608};
    static readonly SemaphoreSlim NorthstarFeedGate=new SemaphoreSlim(1);
    static List<ListedServer> NorthstarSnapshot;
    static DateTime NorthstarFetched;
    long? NorthstarPlayers;
    DateTime NorthstarPlayersAt;
    static List<ListedServer> ReadNorthstarServers(string json) {
        var values=new JavaScriptSerializer{MaxJsonLength=8388608}.DeserializeObject(json) as object[];
        if(values==null || values.Length>10000)throw new FormatException("Northstar's server list is unavailable.");
        var result=new List<ListedServer>();var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var value in values) {
            var item=ServerObject(value);string id=ServerText(item,"id");
            if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[a-fA-F0-9]{32}\z"))throw new FormatException("Invalid Northstar server identity.");
            int players=ModernWarfareSlotCount(item,"playerCount"),capacity=ModernWarfareSlotCount(item,"maxPlayers");
            if(capacity<1 || players>capacity)throw new FormatException("Invalid Northstar player slots.");
            if(!seen.Add(id))continue;
            string name=System.Text.RegularExpressions.Regex.Replace(ServerText(item,"name"),@"\^[a-fA-F0-9]{8}","");
            result.Add(new ListedServer{Address=id,Name=String.IsNullOrWhiteSpace(name)?"Northstar · "+id:name,Map=ServerText(item,"map"),Mode=ServerText(item,"playlist"),GameType="NORTHSTAR",Region=ServerText(item,"region"),Players=players,Capacity=capacity,Ping=-1,
                Note=ModFlag(item,"hasPassword")?"Password required":""});
        }
        return result;
    }
    static async Task<List<ListedServer>> FetchNorthstarServers() {
        await NorthstarFeedGate.WaitAsync();
        try {
            if(NorthstarSnapshot!=null && DateTime.UtcNow-NorthstarFetched<TimeSpan.FromSeconds(15))return NorthstarSnapshot.ToList();
            var servers=ReadNorthstarServers(await NorthstarHttp.GetStringAsync("https://northstar.tf/client/servers"));NorthstarSnapshot=servers;NorthstarFetched=DateTime.UtcNow;return servers.ToList();
        }finally{NorthstarFeedGate.Release();}
    }
    async Task RefreshNorthstarCount() {
        try {var servers=await FetchNorthstarServers();NorthstarPlayers=servers.Sum(server=>(long)server.Players);NorthstarPlayersAt=DateTime.UtcNow;}
        catch {NorthstarPlayers=null;throw;}
    }
    void UpdateNorthstarBadge(Panel card) {
        var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null)return;
        if(!Offline && NorthstarPlayers.HasValue && DateTime.UtcNow-NorthstarPlayersAt<TimeSpan.FromSeconds(90))badge.SetCount(NorthstarPlayers.Value,InterfaceCulture);else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;NavigationHints.SetToolTip(badge,null);
    }
    void ShowNorthstarSetup(CatalogGame game) {
        bool download;
        using(var dialog=CatalogDialog("Setup Titanfall 2 · Northstar",520,350)) {
            var options=new List<RadioButton>();var existing=CatalogChoice(dialog,"I already have the game installed","Link Titanfall 2 and install the official Northstar client.",66,true,options);options.Add(existing);existing.Checked=true;
            var source=CatalogChoice(dialog,"Download the game","Open Titanfall 2 on EA to get and install the base game.",142,!Offline,options);options.Add(source);
            var note=Copy("Requires an owned PC copy and normal EA/Steam sign-in. Northstar downloads separately; accounts and game saves are preserved.",9,Muted);note.AutoSize=false;note.SetBounds(24,218,470,58);dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");if(dialog.ShowDialog(this)!=DialogResult.OK)return;download=source.Checked;
        }
        if(download){OpenTarget(NorthstarInstaller.DownloadGameUrl);return;}
        try {
            string folder=SelectWindowsInstallFolder(this,"Select Titanfall 2 (containing Titanfall2.exe)",CatalogFolder(game));if(folder==null)return;NorthstarInstaller.ValidateGame(folder);
            if(NorthstarInstaller.Ready(folder)){StoreGamePlacement(game,folder,0);ShowPage();}
            else if(Offline)Error("Connect to install Northstar.",null);else StartCatalogDownload(game,folder,new string[0],true);
        }catch(Exception ex){Error("Could not set up Titanfall 2.",ex);}
    }
    void StartNorthstar(CatalogGame game) {
        try {var start=NorthstarInstaller.StartInfo(CatalogFolder(game));Process.Start(start);WriteLog("Started Northstar: "+start.FileName);}
        catch(Exception ex){Error("Could not start Northstar. Ensure EA/Steam is signed in and the game is installed.",ex);}
    }
}
