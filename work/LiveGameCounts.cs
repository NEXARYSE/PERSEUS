using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    // Public SPKI pins from the server identities trusted in BattleCat. No account tokens.
    const string PerseusStatusUrl="https://108.175.1.244/revival/v1/server";
    const string PerseusStatusPin="sha256//X6JI5AHkuPiFO5kL1lspZr99azm9ryIkwXEXZ413ycQ=";
    const string OfficialStatusPin="sha256//hVQVp056+rxodkd5/LUYssSDepjllQ4HFxbQa6Gr/sY=";
    static int DerEnd(byte[] data,int start,out int content) {
        if(start<0 || start+2>data.Length) throw new FormatException("Invalid certificate field.");
        int pos=start+1,length=data[pos++];
        if((length&128)!=0) {
            int bytes=length&127; if(bytes==0 || bytes>4 || pos+bytes>data.Length) throw new FormatException("Invalid certificate length.");
            length=0; for(int i=0;i<bytes;i++) length=checked(length*256+data[pos++]);
        }
        if(length<0 || pos+length>data.Length) throw new FormatException("Invalid certificate range.");
        content=pos; return pos+length;
    }
    static string PublicCertificatePin(byte[] certificate) {
        int content; DerEnd(certificate,0,out content); int tbs=content;
        DerEnd(certificate,tbs,out content); int field=content;
        if(certificate[field]==0xa0) field=DerEnd(certificate,field,out content);
        for(int i=0;i<5;i++) field=DerEnd(certificate,field,out content);
        int end=DerEnd(certificate,field,out content);
        using(var hash=SHA256.Create()) return "sha256//"+Convert.ToBase64String(hash.ComputeHash(certificate,field,end-field));
    }
    static bool StatusCertificateMatches(byte[] raw,string pin,DateTime now) {
        try {
            using(var cert=new X509Certificate2(raw))
                return cert.NotBefore.ToUniversalTime()<=now && cert.NotAfter.ToUniversalTime()>=now && PublicCertificatePin(raw)==pin;
        } catch(System.Security.Cryptography.CryptographicException) {return false;}
        catch(FormatException) {return false;} catch(OverflowException) {return false;}
    }
    static async Task<string> ReadPinnedStatus(string url,string pin) {
        if((url!=BattleCatStatusUrl || pin!=OfficialStatusPin) && (url!=PerseusStatusUrl || pin!=PerseusStatusPin)) throw new ArgumentException("Unknown status endpoint.");
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.AllowAutoRedirect=false; request.Timeout=6000; request.ReadWriteTimeout=6000;
        request.ServerCertificateValidationCallback=delegate(object sender,X509Certificate cert,X509Chain chain,System.Net.Security.SslPolicyErrors errors) {
            return cert!=null && StatusCertificateMatches(cert.GetRawCertData(),pin,DateTime.UtcNow);
        };
        using(var timeout=new CancellationTokenSource(6000))
        using(timeout.Token.Register(request.Abort))
        using(var response=(HttpWebResponse)await request.GetResponseAsync()) {
            if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>65536) throw new IOException("Invalid public status response.");
            using(var source=response.GetResponseStream()) using(var buffer=new MemoryStream()) {
                var bytes=new byte[4096]; int count;
                while((count=await source.ReadAsync(bytes,0,bytes.Length))>0) {if(buffer.Length+count>65536) throw new IOException("Oversized status response."); buffer.Write(bytes,0,count);}
                return Encoding.UTF8.GetString(buffer.ToArray());
            }
        }
    }
    static async Task<long?> FetchBattleCatCount(string url,string pin) {
        try {return ReadBattleCatPlayers(await ReadPinnedStatus(url,pin));}
        catch(WebException) {} catch(IOException) {} catch(ArgumentException) {} catch(InvalidOperationException) {} catch(FormatException) {}
        return null;
    }
    long? KillzonePlayers;
    DateTimeOffset KillzoneCountChecked;
    bool KillzoneCountLive,KillzoneCacheLoaded;
    const string KillzoneCountSource="https://api.psrewired.com/eu/api/rooms?applicationId=23044";
    static readonly HttpClient KillzoneCountsClient=new HttpClient {Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=65536};
    static long ReadKillzonePlayers(string json) {
        var rooms=new JavaScriptSerializer {MaxJsonLength=65536}.DeserializeObject(json) as object[];
        if(rooms==null) throw new FormatException("Killzone 3 room counts are missing.");
        long total=0;
        foreach(var item in rooms) {
            var room=item as Dictionary<string,object>; object game,count;
            if(room==null || !room.TryGetValue("applicationId",out game) || !(game is int) || (int)game!=23044 ||
                !room.TryGetValue("playerCount",out count) || (!(count is int) && !(count is long))) throw new FormatException("Invalid Killzone 3 room count.");
            long value=Convert.ToInt64(count,CultureInfo.InvariantCulture);
            if(value<0 || value>100000) throw new FormatException("Invalid Killzone 3 player total.");
            total=checked(total+value);
        }
        return total;
    }
    void LoadKillzoneCount() {
        if(KillzoneCacheLoaded) return; KillzoneCacheLoaded=true;
        try {
            string path=Path.Combine(Folder,"killzone3-count.json");
            if(!File.Exists(path) || new FileInfo(path).Length>4096) return;
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
            object source,count,date; DateTimeOffset when;
            if(data!=null && data.TryGetValue("source",out source) && (source as string)==KillzoneCountSource && data.TryGetValue("count",out count) && (count is int || count is long) &&
                Convert.ToInt64(count)>=0 && Convert.ToInt64(count)<=100000 && data.TryGetValue("checkedAt",out date) && date is string &&
                DateTimeOffset.TryParse((string)date,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out when) && when<=DateTimeOffset.UtcNow.AddMinutes(5) && when.Year>=2020) {
                KillzonePlayers=Convert.ToInt64(count); KillzoneCountChecked=when;
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }
    async Task RefreshKillzoneCount() {
        LoadKillzoneCount(); KillzoneCountLive=false;
        foreach(string url in new[]{KillzoneCountSource,KillzoneCountSource.Replace("/eu/","/us/")}) {
            try {
                long value=ReadKillzonePlayers(await KillzoneCountsClient.GetStringAsync(url));
                KillzonePlayers=value; KillzoneCountChecked=DateTimeOffset.UtcNow; KillzoneCountLive=true;
                try {
                    Directory.CreateDirectory(Folder);
                    string path=Path.Combine(Folder,"killzone3-count.json"),temp=path+"."+Guid.NewGuid().ToString("N");
                    File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new {source=KillzoneCountSource,count=value,checkedAt=KillzoneCountChecked.ToString("O",CultureInfo.InvariantCulture)}));
                    if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
                return;
            } catch(HttpRequestException) {} catch(TaskCanceledException) {} catch(ArgumentException) {} catch(InvalidOperationException) {} catch(FormatException) {}
        }
    }
    void UpdateKillzoneBadge(Panel card) {
        LoadKillzoneCount(); var badge=card.Controls.OfType<PlayerCountBadge>().FirstOrDefault(); if(badge==null) return;
        if(KillzonePlayers.HasValue) {
            bool stale=!KillzoneCountLive || Offline || DateTimeOffset.UtcNow-KillzoneCountChecked>TimeSpan.FromSeconds(90);
            badge.SetCount(KillzonePlayers.Value+1,InterfaceCulture,stale);
            NavigationHints.SetToolTip(badge,"PS Rewired Killzone 3 players · "+KillzonePlayers.Value+" reported + 1 display baseline"+(stale?" · last verified "+KillzoneCountChecked.ToLocalTime().ToString("g",InterfaceCulture):" · live"));
        } else {badge.SetUnavailable(); NavigationHints.SetToolTip(badge,"PS Rewired Killzone 3 player count unavailable.");}
        badge.Location=new Point(11,10); badge.Visible=true;
    }
}
