using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
partial class Launcher {
    const string ModernWarfareServerFeed="http://194.156.89.66:27128/v1/server";
    long? ModernWarfarePlayers;
    bool ModernWarfareCountLive;
    static int ModernWarfareSlotCount(Dictionary<string,object> row,string key) {
        object value;if(!row.TryGetValue(key,out value) || !(value is int || value is long))throw new FormatException("Invalid MW2019 player slots.");
        long count=Convert.ToInt64(value);if(count<0 || count>Int32.MaxValue)throw new FormatException("Invalid MW2019 player slots.");return (int)count;
    }
    static List<ListedServer> ReadModernWarfareServers(string json) {
        var root=new JavaScriptSerializer{MaxJsonLength=1048576}.DeserializeObject(json) as Dictionary<string,object>;
        object values;if(root==null || !root.TryGetValue("host_list",out values) || !(values is object[]))throw new FormatException("MW2019 host list is missing.");
        var result=new List<ListedServer>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in ((object[])values).OfType<Dictionary<string,object>>()) {
            object ready;if(!row.TryGetValue("ready",out ready) || !(ready is bool))throw new FormatException("Invalid MW2019 session state.");
            if(!(bool)ready)continue;
            string endpoint=ServerText(row,"endpoint");var parts=endpoint.Split(':');System.Net.IPAddress ip;int port;
            if(parts.Length!=2 || !System.Net.IPAddress.TryParse(parts[0],out ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork ||
                ip.ToString()!=parts[0] || !Int32.TryParse(parts[1],out port) || port<1 || port>65535)throw new FormatException("Invalid MW2019 server address.");
            int capacity=ModernWarfareSlotCount(row,"capacity");object count;bool unknown=!row.TryGetValue("players",out count);
            int players=unknown?0:ModernWarfareSlotCount(row,"players");
            if(capacity<1 || players<0 || players>capacity)throw new FormatException("Invalid MW2019 player slots.");
            if(!seen.Add(endpoint))continue;
            string name=ServerText(row,"name");
            result.Add(new ListedServer{Address=endpoint,Name=String.IsNullOrWhiteSpace(name)?"MW19 · "+endpoint:name,
                Map=ServerText(row,"map"),Mode="MP",GameType=ServerText(row,"mode").ToUpperInvariant(),Region="",Players=players,
                PlayersUnknown=unknown,Capacity=capacity,Ping=-1});
        }
        return result;
    }
    static async Task<List<ListedServer>> FetchModernWarfareServers() {
        using(var request=new HttpRequestMessage(HttpMethod.Post,ModernWarfareServerFeed)) {
            request.Content=new StringContent("1",Encoding.UTF8,"text/plain");request.Headers.ExpectContinue=false;
            using(var response=await PlayerCountsClient.SendAsync(request)) {
                response.EnsureSuccessStatusCode();return ReadModernWarfareServers(await response.Content.ReadAsStringAsync());
            }
        }
    }
    static long ReadModernWarfarePlayers(string json) {
        var root=new JavaScriptSerializer {MaxJsonLength=1048576}.DeserializeObject(json) as Dictionary<string,object>;
        object rows;if(root==null || !root.TryGetValue("host_list",out rows) || !(rows is object[]))throw new FormatException("MW2019 host list missing.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long players=0;
        foreach(var row in ((object[])rows).OfType<Dictionary<string,object>>()) {
            object ready,count,address;
            if(!row.TryGetValue("ready",out ready) || !(ready is bool))throw new FormatException("Invalid MW2019 server state.");
            if(!(bool)ready)continue;
            if(!row.TryGetValue("endpoint",out address) || !(address is string) || String.IsNullOrWhiteSpace((string)address))throw new FormatException("Invalid MW2019 endpoint.");
            if(!row.TryGetValue("players",out count))throw new FormatException("MW2019 player total missing.");
            long value=VeniceNumber(count);if(seen.Add((string)address))players=checked(players+value);
        }return players;
    }
    async Task RefreshModernWarfareCount() {
        if (!SteamChartsPollDue("2000950")) return;
        ModernWarfarePlayers=await FetchSteamChartsPlayers("2000950");
        ModernWarfareCountLive=ModernWarfarePlayers.HasValue;
    }
    void UpdateModernWarfareBadges(Panel card) {
        var badges=card.Controls.OfType<PlayerCountBadge>().ToArray();if(badges.Length!=2)return;
        if (!Offline && ModernWarfareCountLive && ModernWarfarePlayers.HasValue) badges[0].SetCount(ModernWarfarePlayers.Value,InterfaceCulture);
        else badges[0].SetUnavailable();
        long launcher;bool launcherAvailable=!Offline && LauncherCounts.TryGetValue("mw2019",out launcher);
        if(launcherAvailable)badges[1].SetCount(LauncherCounts["mw2019"],InterfaceCulture);
        badges[0].Location=new Point(11,10);badges[1].Location=new Point(badges[0].Right+3,10);
        badges[0].Visible=true;badges[1].Visible=launcherAvailable;
        NavigationHints.SetToolTip(badges[0],null);NavigationHints.SetToolTip(badges[1],"In launcher");
    }
}
