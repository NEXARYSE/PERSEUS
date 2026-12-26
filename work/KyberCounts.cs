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
    const string KyberDiscordCountSource="https://discord.com/api/v10/invites/kyber?with_counts=true";
    static readonly HttpClient KyberDiscordCountClient=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=32768};
    long? KyberDiscordPlayers;
    DateTimeOffset KyberDiscordCountAt,LastKyberDiscordPoll;
    bool KyberDiscordCountLive,KyberDiscordCacheLoaded;
    static long ReadKyberDiscordPlayers(string json) {
        var serializer=new JavaScriptSerializer {MaxJsonLength=32768};
        var root=serializer.DeserializeObject(json) as Dictionary<string,object>;
        object guild,count,id;
        if(root==null || !root.TryGetValue("guild",out guild) || !root.TryGetValue("approximate_presence_count",out count))throw new FormatException("Discord count missing.");
        var server=guild as Dictionary<string,object>;
        if(server==null || !server.TryGetValue("id",out id) || (id as string)!="305338604316655616")throw new FormatException("Unexpected Discord community.");
        return VeniceNumber(count);
    }
    void LoadKyberDiscordCount() {
        if(KyberDiscordCacheLoaded) return;KyberDiscordCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"kyber-discord-count.json");if(!File.Exists(path) || new FileInfo(path).Length>32768) return;
            var root=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            object source,count,date;DateTimeOffset at;
            if(root!=null && root.TryGetValue("source",out source) && (source as string)==KyberDiscordCountSource && root.TryGetValue("players",out count) &&
                root.TryGetValue("checkedAt",out date) && date is string && DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) &&
                at.Year>=2020 && at<=DateTimeOffset.UtcNow.AddMinutes(5)) {KyberDiscordPlayers=VeniceNumber(count);KyberDiscordCountAt=at;}
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(FormatException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshKyberDiscordCount() {
        LoadKyberDiscordCount();if(DateTimeOffset.UtcNow-LastKyberDiscordPoll<TimeSpan.FromSeconds(60)) return;LastKyberDiscordPoll=DateTimeOffset.UtcNow;
        try {
            KyberDiscordPlayers=ReadKyberDiscordPlayers(await KyberDiscordCountClient.GetStringAsync(KyberDiscordCountSource));
            KyberDiscordCountAt=DateTimeOffset.UtcNow;KyberDiscordCountLive=true;
            try {
                Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"kyber-discord-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=KyberDiscordCountSource,players=KyberDiscordPlayers.Value,checkedAt=KyberDiscordCountAt.ToString("O",CultureInfo.InvariantCulture)}));
                if(File.Exists(path)) File.Replace(temp,path,null);else File.Move(temp,path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        } catch(HttpRequestException) {KyberDiscordCountLive=false;} catch(TaskCanceledException) {KyberDiscordCountLive=false;}
        catch(FormatException) {KyberDiscordCountLive=false;} catch(ArgumentException) {KyberDiscordCountLive=false;} catch(InvalidOperationException) {KyberDiscordCountLive=false;}
    }
    void UpdateKyberDiscordBadge(Panel card) {
        LoadKyberDiscordCount();var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null) return;
        if(KyberDiscordPlayers.HasValue) badge.SetCount(KyberDiscordPlayers.Value,InterfaceCulture,!KyberDiscordCountLive || Offline || DateTimeOffset.UtcNow-KyberDiscordCountAt>TimeSpan.FromMinutes(2));
        else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;
        NavigationHints.SetToolTip(badge,"KYBER Discord online members");
    }
}
