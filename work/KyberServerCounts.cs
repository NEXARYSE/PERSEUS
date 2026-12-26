using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
static class KyberServerCounts {
    [DllImport("winhttp.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr WinHttpOpen(string agent,uint access,string proxy,string bypass,uint flags);
    [DllImport("winhttp.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr WinHttpConnect(IntPtr session,string host,ushort port,uint reserved);
    [DllImport("winhttp.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr WinHttpOpenRequest(IntPtr connect,string verb,string path,string version,string referer,IntPtr accept,uint flags);
    [DllImport("winhttp.dll",SetLastError=true)] static extern bool WinHttpSetOption(IntPtr handle,uint option,ref uint value,uint size);
    [DllImport("winhttp.dll",SetLastError=true)] static extern bool WinHttpSetTimeouts(IntPtr handle,int resolve,int connect,int send,int receive);
    [DllImport("winhttp.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool WinHttpSendRequest(IntPtr request,string headers,uint headerLength,byte[] body,uint length,uint total,IntPtr context);
    [DllImport("winhttp.dll",SetLastError=true)] static extern bool WinHttpReceiveResponse(IntPtr request,IntPtr reserved);
    [DllImport("winhttp.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool WinHttpQueryHeaders(IntPtr request,uint level,string name,ref uint value,ref uint length,IntPtr index);
    [DllImport("winhttp.dll",SetLastError=true)] static extern bool WinHttpReadData(IntPtr request,byte[] buffer,uint size,out uint read);
    [DllImport("winhttp.dll")] static extern bool WinHttpCloseHandle(IntPtr handle);
    static void Require(bool success) {if(!success)throw new IOException("KYBER request failed: "+Marshal.GetLastWin32Error());}
    internal sealed class Entry {internal string Id,Name,Map,Mode,Region;internal int Players,Capacity;}
    internal static async Task<long> Fetch() {return (await FetchList()).LongCount();}
    internal static Task<List<Entry>> FetchList() {return Task.Run(()=> {
        IntPtr session=IntPtr.Zero,connection=IntPtr.Zero,request=IntPtr.Zero;
        try {
            session=WinHttpOpen("PERSEUS server counts",4,null,null,0);Require(session!=IntPtr.Zero);
            uint protocol=1;Require(WinHttpSetOption(session,133,ref protocol,4));
            Require(WinHttpSetTimeouts(session,8000,8000,8000,8000));
            connection=WinHttpConnect(session,"api-rpc.prod.kyber.gg",443,0);Require(connection!=IntPtr.Zero);
            request=WinHttpOpenRequest(connection,"POST","/kyber_api.ServerBrowser/GetServers",null,null,IntPtr.Zero,0x800000);Require(request!=IntPtr.Zero);
            byte[] body=new byte[5];string headers="Content-Type: application/grpc\r\nTE: trailers\r\n";
            Require(WinHttpSendRequest(request,headers,(uint)headers.Length,body,5,5,IntPtr.Zero));Require(WinHttpReceiveResponse(request,IntPtr.Zero));
            uint status=0,size=4;Require(WinHttpQueryHeaders(request,19|0x20000000,null,ref status,ref size,IntPtr.Zero));if(status!=200)throw new IOException("KYBER HTTP "+status);
            using(var data=new MemoryStream()) {
                byte[] buffer=new byte[65536];uint count;
                while(true){Require(WinHttpReadData(request,buffer,(uint)buffer.Length,out count));if(count==0)break;if(data.Length+count>8388608)throw new IOException("Oversized KYBER response.");data.Write(buffer,0,(int)count);}
                return ReadList(data.ToArray());
            }
        } finally {if(request!=IntPtr.Zero)WinHttpCloseHandle(request);if(connection!=IntPtr.Zero)WinHttpCloseHandle(connection);if(session!=IntPtr.Zero)WinHttpCloseHandle(session);}
    });}
    static ulong Number(byte[] data,ref int p,int end) {ulong value=0;for(int shift=0;shift<64;shift+=7){if(p>=end)throw new FormatException();byte b=data[p++];value|=(ulong)(b&127)<<shift;if((b&128)==0)return value;}throw new FormatException();}
    static IEnumerable<Tuple<int,byte[]>> Bytes(byte[] data) {
        int p=0;while(p<data.Length){ulong tag=Number(data,ref p,data.Length);int field=(int)(tag>>3),wire=(int)(tag&7);if(field==0)throw new FormatException();
            if(wire==0){Number(data,ref p,data.Length);continue;}
            if(wire==1){p+=8;}else if(wire==5){p+=4;}else if(wire==2){ulong n=Number(data,ref p,data.Length);if(n>(ulong)(data.Length-p))throw new FormatException();byte[] value=new byte[(int)n];Buffer.BlockCopy(data,p,value,0,(int)n);p+=(int)n;yield return Tuple.Create(field,value);}else throw new FormatException();if(p>data.Length)throw new FormatException();
        }
    }
    static string Text(byte[] data,int field) {var v=Bytes(data).FirstOrDefault(x=>x.Item1==field);return v==null?"":System.Text.Encoding.UTF8.GetString(v.Item2);}
    static int Integer(byte[] data,int field) {
        int p=0;while(p<data.Length){ulong tag=Number(data,ref p,data.Length);int f=(int)(tag>>3),w=(int)(tag&7);
            if(w==0){ulong value=Number(data,ref p,data.Length);if(f==field){if(value>1000000)throw new FormatException();return (int)value;}}
            else if(w==2){ulong n=Number(data,ref p,data.Length);if(n>(ulong)(data.Length-p))throw new FormatException();p+=(int)n;}
            else if(w==1)p+=8;else if(w==5)p+=4;else throw new FormatException();
        }return 0;
    }
    internal static long Read(byte[] framed) {return ReadList(framed).LongCount();}
    internal static List<Entry> ReadList(byte[] framed) {
        if(framed.Length<5 || framed[0]!=0)throw new FormatException("Missing KYBER server list.");
        long length=((long)framed[1]<<24)|((long)framed[2]<<16)|((long)framed[3]<<8)|framed[4];
        if(length>framed.Length-5)throw new FormatException();byte[] message=new byte[(int)length];Buffer.BlockCopy(framed,5,message,0,(int)length);
        var entries=new Dictionary<string,Entry>();
        foreach(var server in Bytes(message).Where(field=>field.Item1==3)) {
            string id=Text(server.Item2,1);if(id.Length==0)throw new FormatException();
            var level=Bytes(server.Item2).FirstOrDefault(field=>field.Item1==3);
            entries[id]=new Entry {Id=id,Name=Text(server.Item2,2),Region=Text(server.Item2,16),Players=Integer(server.Item2,9),Capacity=Integer(server.Item2,10),Map=level==null?"":Text(level.Item2,3),Mode=level==null?"":Text(level.Item2,4)};
            if(level!=null){if(entries[id].Map.Length==0)entries[id].Map=Text(level.Item2,1);if(entries[id].Mode.Length==0)entries[id].Mode=Text(level.Item2,2);}
        }
        return entries.Values.ToList();
    }
}