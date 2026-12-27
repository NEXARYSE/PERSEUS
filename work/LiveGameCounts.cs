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
    const string MalsStatusUrl="https://195.26.247.55/revival/v1/server";
    const string MalsStatusPin="sha256//ZoSoBqY3FmWVHpn128BLZ/gQ/fyfDTRW0VfYz9/L0iQ=";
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
        if((url!=BattleCatStatusUrl || pin!=OfficialStatusPin) && (url!=MalsStatusUrl || pin!=MalsStatusPin)) throw new ArgumentException("Unknown status endpoint.");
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
    static bool IsBattleCatServerStatus(string json) {
        var data=new JavaScriptSerializer {MaxJsonLength=65536}.DeserializeObject(json) as Dictionary<string,object>;
        object protocol,version;
        return data!=null && data.TryGetValue("protocol",out protocol) && (protocol as string)=="xdefiant-revival" && data.TryGetValue("protocolVersion",out version) && version is int && ((int)version==1 || (int)version==2);
    }
    static async Task<bool> FetchBattleCatOnline(string url,string pin) {
        try {return IsBattleCatServerStatus(await ReadPinnedStatus(url,pin));}
        catch(WebException) {}catch(IOException) {}catch(ArgumentException) {}catch(InvalidOperationException) {}
        return false;
    }
}
