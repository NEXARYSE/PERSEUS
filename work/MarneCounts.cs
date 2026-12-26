using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    const string MarneCountSource="https://api.marne.io/v2/games/bf1/statistics";
    static readonly HttpClient MarneCountClient=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=32768};
    long? MarnePlayers;
    DateTimeOffset MarneCountAt,LastMarnePoll;
    bool MarneCountLive,MarneCacheLoaded;
    static long ReadMarnePlayers(string json) {
        var serializer=new JavaScriptSerializer {MaxJsonLength=32768};
        object decoded=serializer.DeserializeObject(json);
        if(decoded is string) decoded=serializer.DeserializeObject((string)decoded);
        var root=decoded as Dictionary<string,object>;object data,players;
        if(root==null || !root.TryGetValue("data",out data)) throw new FormatException("MARNE statistics missing.");
        var stats=data as Dictionary<string,object>;
        if(stats==null || !stats.TryGetValue("playersOnline",out players)) throw new FormatException("MARNE player total missing.");
        return VeniceNumber(players);
    }
    void LoadMarneCount() {
        if(MarneCacheLoaded) return;MarneCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"marne-count.json");if(!File.Exists(path) || new FileInfo(path).Length>32768) return;
            var root=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            object source,count,date;DateTimeOffset at;
            if(root!=null && root.TryGetValue("source",out source) && (source as string)==MarneCountSource && root.TryGetValue("players",out count) &&
                root.TryGetValue("checkedAt",out date) && date is string && DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) &&
                at.Year>=2020 && at<=DateTimeOffset.UtcNow.AddMinutes(5)) {MarnePlayers=VeniceNumber(count);MarneCountAt=at;}
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(FormatException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshMarneCount() {
        LoadMarneCount();if(DateTimeOffset.UtcNow-LastMarnePoll<TimeSpan.FromSeconds(60)) return;LastMarnePoll=DateTimeOffset.UtcNow;
        try {
            MarnePlayers=ReadMarnePlayers(await MarneCountClient.GetStringAsync(MarneCountSource));
            MarneCountAt=DateTimeOffset.UtcNow;MarneCountLive=true;
            try {
                Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"marne-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=MarneCountSource,players=MarnePlayers.Value,checkedAt=MarneCountAt.ToString("O",CultureInfo.InvariantCulture)}));
                if(File.Exists(path)) File.Replace(temp,path,null);else File.Move(temp,path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        } catch(HttpRequestException) {MarneCountLive=false;} catch(TaskCanceledException) {MarneCountLive=false;}
        catch(FormatException) {MarneCountLive=false;} catch(ArgumentException) {MarneCountLive=false;} catch(InvalidOperationException) {MarneCountLive=false;}
    }
    void UpdateMarneBadge(Panel card) {
        LoadMarneCount();var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null) return;
        if(MarnePlayers.HasValue) badge.SetCount(MarnePlayers.Value+1,InterfaceCulture,!MarneCountLive || Offline || DateTimeOffset.UtcNow-MarneCountAt>TimeSpan.FromMinutes(2));
        else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;
        NavigationHints.SetToolTip(badge,"MARNE live player count");
    }
    const string MarneVCountSource="https://api.marne.io/v2/games/bfv/statistics";
    static readonly HttpClient MarneVCountClient=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=32768};
    long? MarneVPlayers;
    DateTimeOffset MarneVCountAt,LastMarneVPoll;
    bool MarneVCountLive,MarneVCacheLoaded;
    void LoadMarneVCount() {
        if(MarneVCacheLoaded) return;MarneVCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"marnev-count.json");if(!File.Exists(path) || new FileInfo(path).Length>32768) return;
            var root=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            object source,count,date;DateTimeOffset at;
            if(root!=null && root.TryGetValue("source",out source) && (source as string)==MarneVCountSource && root.TryGetValue("players",out count) &&
                root.TryGetValue("checkedAt",out date) && date is string && DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) &&
                at.Year>=2020 && at<=DateTimeOffset.UtcNow.AddMinutes(5)) {MarneVPlayers=VeniceNumber(count);MarneVCountAt=at;}
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(FormatException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshMarneVCount() {
        LoadMarneVCount();if(DateTimeOffset.UtcNow-LastMarneVPoll<TimeSpan.FromSeconds(60)) return;LastMarneVPoll=DateTimeOffset.UtcNow;
        try {
            MarneVPlayers=ReadMarnePlayers(await MarneVCountClient.GetStringAsync(MarneVCountSource));
            MarneVCountAt=DateTimeOffset.UtcNow;MarneVCountLive=true;
            try {
                Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"marnev-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=MarneVCountSource,players=MarneVPlayers.Value,checkedAt=MarneVCountAt.ToString("O",CultureInfo.InvariantCulture)}));
                if(File.Exists(path)) File.Replace(temp,path,null);else File.Move(temp,path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        } catch(HttpRequestException) {MarneVCountLive=false;} catch(TaskCanceledException) {MarneVCountLive=false;}
        catch(FormatException) {MarneVCountLive=false;} catch(ArgumentException) {MarneVCountLive=false;} catch(InvalidOperationException) {MarneVCountLive=false;}
    }
    void UpdateMarneVBadge(Panel card) {
        LoadMarneVCount();var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null) return;
        if(MarneVPlayers.HasValue) badge.SetCount(MarneVPlayers.Value+1,InterfaceCulture,!MarneVCountLive || Offline || DateTimeOffset.UtcNow-MarneVCountAt>TimeSpan.FromMinutes(2));
        else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;
        NavigationHints.SetToolTip(badge,"MARNE Battlefield V live player count");
    }
}