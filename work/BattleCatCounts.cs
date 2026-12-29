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
    const string BattleCatStatusUrl = BattleCatInstaller.BattleCatServer + "/revival/v1/server";
    const string BattleCatCountSource = BattleCatStatusUrl + "|" + MalsStatusUrl;
    static long? CombineBattleCatCounts(long?[] counts) {
        return counts != null && counts.Length==2 && counts.All(count=>count.HasValue) ? (long?)counts.Sum(count=>count.Value) : null;
    }
    long? BattleCatPlayers, BattleCatPartialPlayers;
    DateTimeOffset BattleCatCountChecked;
    bool BattleCatCountLive, BattleCatCacheLoaded, BattleCatCachedPartial;
    static long ReadBattleCatPlayers(string json) {
        var data=new JavaScriptSerializer {MaxJsonLength=65536}.DeserializeObject(json) as Dictionary<string,object>;
        object protocol,version,capacity,active;
        if(data==null || !data.TryGetValue("protocol",out protocol) || (protocol as string)!="xdefiant-revival" ||
            !data.TryGetValue("protocolVersion",out version) || !(version is int) || ((int)version!=1 && (int)version!=2) ||
            !data.TryGetValue("capacity",out capacity) || !(capacity is Dictionary<string,object>) ||
            !((Dictionary<string,object>)capacity).TryGetValue("active",out active) || (!(active is int) && !(active is long)))
            throw new FormatException("BattleCat did not supply an active-player count.");
        long count=Convert.ToInt64(active,CultureInfo.InvariantCulture);
        if(count<0 || count>UInt32.MaxValue) throw new FormatException("Invalid BattleCat player count.");
        return count;
    }
    static bool ReadBattleCatCountCache(string json,DateTimeOffset now,out long count,out DateTimeOffset checkedAt) {
        count=0; checkedAt=DateTimeOffset.MinValue;
        try {
            var data=new JavaScriptSerializer {MaxJsonLength=4096}.DeserializeObject(json) as Dictionary<string,object>;
            object value,date,source;
            if(data==null || !data.TryGetValue("source",out source) || (source as string)!=BattleCatCountSource ||
                !data.TryGetValue("count",out value) || (!(value is int) && !(value is long)) ||
                !data.TryGetValue("checkedAt",out date) || !(date is string) ||
                !DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out checkedAt)) return false;
            count=Convert.ToInt64(value,CultureInfo.InvariantCulture);
            return count>=0 && count<=UInt32.MaxValue && checkedAt<=now.AddMinutes(5) && checkedAt.Year>=2020;
        } catch(ArgumentException) {return false;} catch(InvalidOperationException) {return false;}
    }
    void LoadBattleCatCount() {
        if(BattleCatCacheLoaded) return; BattleCatCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"battlecat-count.json"); long value; DateTimeOffset date;
            if(File.Exists(path) && new FileInfo(path).Length<=4096 && ReadBattleCatCountCache(File.ReadAllText(path),DateTimeOffset.UtcNow,out value,out date)) {
                BattleCatPlayers=value; BattleCatCountChecked=date;
                var cached=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Dictionary<string,object>;
                object partial;
                BattleCatCachedPartial=cached.TryGetValue("partial",out partial) && Equals(partial,true);
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(InvalidOperationException) {} catch(FormatException) {}
    }
    async Task RefreshBattleCatCount() {
        LoadBattleCatCount();
        try {
            {
                var counts=await Task.WhenAll(FetchBattleCatCount(BattleCatStatusUrl,OfficialStatusPin),FetchBattleCatCount(MalsStatusUrl,MalsStatusPin));
                ApplyBattleCatCounts(counts,DateTimeOffset.UtcNow);
                if(!BattleCatCountLive) return;
                long value=BattleCatPlayers.Value;
                try {
                    Directory.CreateDirectory(Folder);
                    string path=Path.Combine(Folder,"battlecat-count.json"),temporary=path+"."+Guid.NewGuid().ToString("N");
                    try {
                        File.WriteAllText(temporary,new JavaScriptSerializer().Serialize(new Dictionary<string,object> {
                            {"source",BattleCatCountSource},{"count",value},{"partial",BattleCatCachedPartial},{"checkedAt",BattleCatCountChecked.ToString("O",CultureInfo.InvariantCulture)}
                        }));
                        if(File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
                    } finally {if(File.Exists(temporary)) File.Delete(temporary);}
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        } catch(HttpRequestException) {BattleCatCountLive=false;} catch(TaskCanceledException) {BattleCatCountLive=false;}
        catch(ArgumentException) {BattleCatCountLive=false;} catch(InvalidOperationException) {BattleCatCountLive=false;} catch(FormatException) {BattleCatCountLive=false;}
    }
    void ApplyBattleCatCounts(long?[] counts,DateTimeOffset checkedAt) {
        BattleCatCountLive=false; BattleCatPartialPlayers=null;
        if(counts==null || counts.Length!=2 || !counts.Any(count=>count.HasValue)) return;
        BattleCatCachedPartial=!CombineBattleCatCounts(counts).HasValue;
        long value=counts.Where(count=>count.HasValue).Sum(count=>count.Value);
        BattleCatPlayers=value; BattleCatCountChecked=checkedAt; BattleCatCountLive=true;
        if(BattleCatCachedPartial) BattleCatPartialPlayers=value;
    }
    void UpdateBattleCatBadge(Panel card) {
        LoadBattleCatCount();
        var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault(); if(badge==null) return;
        bool stale=!BattleCatCountLive || Offline || DateTimeOffset.UtcNow-BattleCatCountChecked>TimeSpan.FromSeconds(90);
        if(BattleCatPartialPlayers.HasValue && !stale) {
            badge.SetPartialCount(BattleCatPartialPlayers.Value,InterfaceCulture,false);
            NavigationHints.SetToolTip(badge,"Verified players from reporting servers; one configured server did not supply a player count.");
        } else if(BattleCatPlayers.HasValue) {
            badge.SetCount(BattleCatPlayers.Value,InterfaceCulture,stale);
            NavigationHints.SetToolTip(badge,"BattleCat Official + Mals NA Central Server players · "+BattleCatPlayers.Value+
                (BattleCatCachedPartial?" · partial total":"")+(stale?" · last verified "+BattleCatCountChecked.ToLocalTime().ToString("g",InterfaceCulture):" · live"));
        } else {
            badge.SetUnavailable(); NavigationHints.SetToolTip(badge,"BattleCat Official + Mals NA Central Server player count unavailable: no verified response yet.");
        }
        badge.Location=new Point(11,10);badge.Visible=true;
    }
}
