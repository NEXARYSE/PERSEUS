using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    const string VeniceCountSource="https://census-api.cetteup.com/v1/samples?game=vu&perPage=100";
    sealed class VeniceTotals {public long Players,Servers;public DateTimeOffset At;}
    VeniceTotals VeniceCount;
    bool VeniceCountLive,VeniceCacheLoaded;
    DateTimeOffset LastVenicePoll;
    static readonly HttpClient VeniceCountsClient=new HttpClient {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=131072};
    static long VeniceNumber(object value) {
        if(!(value is int) && !(value is long)) throw new FormatException("Invalid VU count.");
        long count=Convert.ToInt64(value,CultureInfo.InvariantCulture);
        if(count<0 || count>1000000) throw new FormatException("Invalid VU total.");
        return count;
    }
    static VeniceTotals ReadVeniceTotals(string json,DateTimeOffset now) {
        var data=new JavaScriptSerializer {MaxJsonLength=131072}.DeserializeObject(json) as Dictionary<string,object>;
        object samples,source;
        if(data==null || !data.TryGetValue("samples",out samples) || !(samples is object[]) ||
            (data.TryGetValue("source",out source) && (source as string)!=VeniceCountSource)) throw new FormatException("VU samples are missing.");
        VeniceTotals newest=null;
        foreach(var item in (object[])samples) {
            var sample=item as Dictionary<string,object>;object date,readings;DateTimeOffset at;
            if(sample==null || !sample.TryGetValue("timestamp",out date) || !(date is string) ||
                !DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) || at>now.AddMinutes(5) || at.Year<2020 ||
                !sample.TryGetValue("readings",out readings) || !(readings is object[])) throw new FormatException("Invalid VU sample.");
            foreach(var value in (object[])readings) {
                var reading=value as Dictionary<string,object>;object game,players,servers;
                if(reading==null || !reading.TryGetValue("game",out game) || (game as string)!="vu") continue;
                if(!reading.TryGetValue("players",out players) || !reading.TryGetValue("servers",out servers)) throw new FormatException("VU totals missing.");
                var result=new VeniceTotals {Players=VeniceNumber(players),Servers=VeniceNumber(servers),At=at};
                if(newest==null || result.At>newest.At) newest=result;
            }
        }
        if(newest==null) throw new FormatException("No VU reading available.");
        return newest;
    }
    void LoadVeniceCount() {
        if(VeniceCacheLoaded) return;VeniceCacheLoaded=true;
        try {string path=Path.Combine(Folder,"vu-count.json");if(File.Exists(path) && new FileInfo(path).Length<=131072) VeniceCount=ReadVeniceTotals(File.ReadAllText(path),DateTimeOffset.UtcNow);}
        catch(IOException) {} catch(UnauthorizedAccessException) {} catch(FormatException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshVeniceCount() {
        LoadVeniceCount();
        if(DateTimeOffset.UtcNow-LastVenicePoll<TimeSpan.FromMinutes(2)) return;
        LastVenicePoll=DateTimeOffset.UtcNow;
        try {
            var value=ReadVeniceTotals(await VeniceCountsClient.GetStringAsync(VeniceCountSource),DateTimeOffset.UtcNow);
            VeniceCount=value;VeniceCountLive=true;
            try {
                Directory.CreateDirectory(Folder);string path=Path.Combine(Folder,"vu-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=VeniceCountSource,samples=new[]{new {timestamp=value.At.ToString("O",CultureInfo.InvariantCulture),readings=new[]{new {game="vu",players=value.Players,servers=value.Servers}}}}}));
                if(File.Exists(path)) File.Replace(temp,path,null);else File.Move(temp,path);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        } catch(HttpRequestException) {VeniceCountLive=false;} catch(TaskCanceledException) {VeniceCountLive=false;}
        catch(FormatException) {VeniceCountLive=false;} catch(ArgumentException) {VeniceCountLive=false;} catch(InvalidOperationException) {VeniceCountLive=false;}
    }
    void UpdateVeniceBadges(Panel card) {
        LoadVeniceCount();var badge=card.Controls.OfType<PlayerCountBadge>().SingleOrDefault();if(badge==null) return;
        if(VeniceCount==null) {
            badge.SetUnavailable();
        }
        else {
            bool stale=!VeniceCountLive || Offline || DateTimeOffset.UtcNow-VeniceCount.At>TimeSpan.FromMinutes(20);
            badge.SetCount(VeniceCount.Players+VeniceCount.Servers,InterfaceCulture,stale);
        }
        badge.Location=new Point(11,10);badge.Visible=true;
        NavigationHints.SetToolTip(badge,"vu live player count");
    }
}

