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
        try {
            using(var request=new HttpRequestMessage(HttpMethod.Post,ModernWarfareServerFeed)) {
                request.Content=new StringContent("1",Encoding.UTF8,"text/plain");
                request.Headers.ExpectContinue=false;
                using(var response=await PlayerCountsClient.SendAsync(request)) {
                    response.EnsureSuccessStatusCode();ModernWarfarePlayers=ReadModernWarfarePlayers(await response.Content.ReadAsStringAsync());ModernWarfareCountLive=true;
                }
            }
        }catch(HttpRequestException){ModernWarfareCountLive=false;}catch(TaskCanceledException){ModernWarfareCountLive=false;}
        catch(FormatException){ModernWarfareCountLive=false;}catch(ArgumentException){ModernWarfareCountLive=false;}catch(InvalidOperationException){ModernWarfareCountLive=false;}
    }
    void UpdateModernWarfareBadges(Panel card) {
        var badges=card.Controls.OfType<PlayerCountBadge>().ToArray();if(badges.Length!=2)return;
        badges[0].SetCount((ModernWarfarePlayers ?? 0)+1,InterfaceCulture,Offline || !ModernWarfareCountLive);
        long launcher;bool launcherAvailable=!Offline && LauncherCounts.TryGetValue("mw2019",out launcher);
        if(launcherAvailable)badges[1].SetCount(LauncherCounts["mw2019"],InterfaceCulture);
        badges[0].Location=new Point(11,10);badges[1].Location=new Point(badges[0].Right+3,10);
        badges[0].Visible=true;badges[1].Visible=launcherAvailable;
        NavigationHints.SetToolTip(badges[0],"Live player count");NavigationHints.SetToolTip(badges[1],"In launcher");
    }
}