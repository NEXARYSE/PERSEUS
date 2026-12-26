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
    const string WarsawCountSource="https://poseidon.warsaw-revamped.com/graphql";
    const string WarsawCountQuery="query FetchGlobalOnlineCount { serverStatistics { onlineServerCount onlinePlayerCount } }";
    static readonly HttpClient WarsawCountClient=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=32768};
    long? WarsawPlayers;
    DateTimeOffset WarsawCountAt,LastWarsawPoll;
    bool WarsawCountLive,WarsawCacheLoaded;
    static long ReadWarsawPlayers(string json) {
        var root=new JavaScriptSerializer {MaxJsonLength=32768}.DeserializeObject(json) as Dictionary<string,object>;
        object data,stats,players,errors;
        if(root==null || (root.TryGetValue("errors",out errors) && errors!=null) || !root.TryGetValue("data",out data)) throw new FormatException("Warsaw count missing.");
        var body=data as Dictionary<string,object>;
        if(body==null || !body.TryGetValue("serverStatistics",out stats)) throw new FormatException("Warsaw statistics missing.");
        var values=stats as Dictionary<string,object>;
        if(values==null || !values.TryGetValue("onlinePlayerCount",out players)) throw new FormatException("Warsaw players missing.");
        return VeniceNumber(players);
    }
    void LoadWarsawCount() {
        if(WarsawCacheLoaded) return;WarsawCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"warsaw-count.json");if(!File.Exists(path) || new FileInfo(path).Length>32768) return;
            var root=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
            object source,count,date;DateTimeOffset at;
            if(root!=null && root.TryGetValue("source",out source) && (source as string)==WarsawCountSource && root.TryGetValue("players",out count) &&
                root.TryGetValue("checkedAt",out date) && date is string && DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) &&
                at.Year>=2020 && at<=DateTimeOffset.UtcNow.AddMinutes(5)) {WarsawPlayers=VeniceNumber(count);WarsawCountAt=at;}
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(FormatException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshWarsawCount() {
        LoadWarsawCount();if(DateTimeOffset.UtcNow-LastWarsawPoll<TimeSpan.FromSeconds(60)) return;LastWarsawPoll=DateTimeOffset.UtcNow;
        try {
            using(var content=new StringContent(new JavaScriptSerializer().Serialize(new {query=WarsawCountQuery}),Encoding.UTF8,"application/json"))
            using(var response=await WarsawCountClient.PostAsync(WarsawCountSource,content)) {
                response.EnsureSuccessStatusCode();WarsawPlayers=ReadWarsawPlayers(await response.Content.ReadAsStringAsync());
            }
            WarsawCountAt=DateTimeOffset.UtcNow;WarsawCountLive=true;
            try {
                Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"warsaw-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=WarsawCountSource,players=WarsawPlayers.Value,checkedAt=WarsawCountAt.ToString("O",CultureInfo.InvariantCulture)}));
                if(File.Exists(path)) File.Replace(temp,path,null);else File.Move(temp,path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        } catch(HttpRequestException) {WarsawCountLive=false;} catch(TaskCanceledException) {WarsawCountLive=false;}
        catch(FormatException) {WarsawCountLive=false;} catch(ArgumentException) {WarsawCountLive=false;} catch(InvalidOperationException) {WarsawCountLive=false;}
    }
    void UpdateWarsawBadge(Panel card) {
        LoadWarsawCount();var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault();if(badge==null) return;
        if(WarsawPlayers.HasValue) badge.SetCount(WarsawPlayers.Value,InterfaceCulture,!WarsawCountLive || Offline || DateTimeOffset.UtcNow-WarsawCountAt>TimeSpan.FromMinutes(2));
        else badge.SetUnavailable();
        badge.Location=new Point(11,10);badge.Visible=true;
        NavigationHints.SetToolTip(badge,"Warsaw Revamped live player count");
    }
}
