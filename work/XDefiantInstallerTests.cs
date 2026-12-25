using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

static class XDefiantInstallerTests {
    static int checks;
    static void Check(bool value,string label) {if(!value) throw new Exception(label);checks++;}
    static void Reject(Action action,string label) {
        try{action();}catch(IOException){checks++;return;}catch(InvalidDataException){checks++;return;}catch(OperationCanceledException){checks++;return;}
        throw new Exception("Accepted "+label);
    }
    sealed class Progress : IProgress<BlackOpsIIInstaller.InstallProgress> {
        internal CancellationTokenSource Cancel;
        internal readonly List<BlackOpsIIInstaller.InstallProgress> Values=new List<BlackOpsIIInstaller.InstallProgress>();
        public void Report(BlackOpsIIInstaller.InstallProgress value) {Values.Add(value);if(Cancel!=null) Cancel.Cancel();}
    }
    sealed class Server : IDisposable {
        readonly HttpListener listener=new HttpListener(); readonly Task task; readonly byte[] data;
        internal readonly List<string> Ranges=new List<string>();
        internal string Url;
        internal bool IgnoreRange,WrongRange,Fail,Truncate;
        internal Server(byte[] bytes) {
            data=bytes;
            var port=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);port.Start();int number=((IPEndPoint)port.LocalEndpoint).Port;port.Stop();
            Url="http://127.0.0.1:"+number+"/archive"; listener.Prefixes.Add("http://127.0.0.1:"+number+"/"); listener.Start();
            task=Task.Run(async delegate {
                while(listener.IsListening) {
                    HttpListenerContext context;
                    try{context=await listener.GetContextAsync();}catch(HttpListenerException){break;}catch(ObjectDisposedException){break;}
                    string range=context.Request.Headers["Range"];
                    lock(Ranges) Ranges.Add(range??"");
                    if(Fail) {context.Response.StatusCode=404;context.Response.ContentLength64=0;context.Response.Close();continue;}
                    long start=0;
                    if(!IgnoreRange && range!=null) {
                        start=Int64.Parse(range.Substring(6).TrimEnd('-'));context.Response.StatusCode=206;
                        context.Response.Headers["Content-Range"]="bytes "+(WrongRange?start+1:start)+"-"+(data.Length-1)+"/"+data.Length;
                    }
                    context.Response.ContentLength64=data.Length-start;
                    if(Truncate) context.Response.KeepAlive=false;
                    try{
                        await context.Response.OutputStream.WriteAsync(data,(int)start,Truncate?Math.Min(65536,data.Length-(int)start):data.Length-(int)start);
                        await context.Response.OutputStream.FlushAsync();
                        if(Truncate) await Task.Delay(150);
                    }catch(HttpListenerException){}catch(IOException){}
                    finally{if(Truncate)context.Response.Abort();else context.Response.Close();}
                }
            });
        }
        public void Dispose(){listener.Stop();listener.Close();task.Wait(3000);}
    }
    static void Zip(string path) {
        using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)) {
            foreach(var pair in new Dictionary<string,string> {
                {"XDefiant/XDefiant.exe","fixture, not executable"},{"XDefiant/version.txt","main_D6126914_C6126671_S6126854_1963_S3_1_CM5"},{"XDefiant/data/dummy.bin","fixture game assets"}
            }) using(var writer=new StreamWriter(zip.CreateEntry(pair.Key).Open()))writer.Write(pair.Value);
        }
    }
    static async Task Run(string root,string clientZip) {
        Directory.CreateDirectory(root);
        byte[] bytes=Enumerable.Range(0,2*1024*1024).Select(i=>(byte)(i%251)).ToArray();
        string cache=Path.Combine(root,"resume.rar");
        using(var server=new Server(bytes)) {
            using(var cancel=new CancellationTokenSource()) {
                try{await XDefiantInstaller.DownloadArchive(server.Url,cache,bytes.Length,new Progress {Cancel=cancel},cancel.Token);throw new Exception("Cancellation ignored");}
                catch(OperationCanceledException){checks++;}
            }
            long partial=new FileInfo(cache).Length;Check(partial>0 && partial<bytes.Length,"pause retains partial bytes");
            await XDefiantInstaller.DownloadArchive(server.Url,cache,bytes.Length,null,CancellationToken.None);
            Check(File.ReadAllBytes(cache).SequenceEqual(bytes),"resumed archive byte equality");
            Check(server.Ranges.Contains("bytes="+partial+"-"),"HTTP Range resumed from retained offset");
        }
        using(var server=new Server(bytes){IgnoreRange=true}) {
            File.WriteAllBytes(cache,bytes.Take(100).ToArray());
            await XDefiantInstaller.DownloadArchive(server.Url,cache,bytes.Length,null,CancellationToken.None);
            Check(File.ReadAllBytes(cache).SequenceEqual(bytes),"200 response restarts instead of appending duplicate bytes");
        }
        using(var server=new Server(bytes){WrongRange=true}) {
            File.WriteAllBytes(cache,bytes.Take(100).ToArray());
            try{await XDefiantInstaller.DownloadArchive(server.Url,cache,bytes.Length,null,CancellationToken.None);throw new Exception("Wrong range accepted");}
            catch(InvalidDataException){Check(new FileInfo(cache).Length==100,"invalid range does not alter cache");}
        }
        using(var failed=new Server(bytes){Fail=true}) using(var fallback=new Server(bytes)) {
            File.WriteAllBytes(cache,bytes.Take(100).ToArray());
            await XDefiantInstaller.DownloadFromMirrors(new[]{failed.Url,fallback.Url},cache,bytes.Length,null,CancellationToken.None);
            Check(File.ReadAllBytes(cache).SequenceEqual(bytes),"404 mirror fallback preserves final bytes");
            Check(fallback.Ranges.Contains("bytes=100-"),"fallback resumes existing cache");
        }
        using(var interrupted=new Server(bytes){Truncate=true}) using(var fallback=new Server(bytes)) {
            File.Delete(cache);
            await XDefiantInstaller.DownloadFromMirrors(new[]{interrupted.Url,fallback.Url},cache,bytes.Length,null,CancellationToken.None);
            Check(File.ReadAllBytes(cache).SequenceEqual(bytes),"mid-transfer mirror failure preserves final bytes");
            Check(fallback.Ranges.Any(range=>range.StartsWith("bytes=") && range!="bytes=0-"),"second mirror resumes first mirror partial bytes");
        }
        string archive=Path.Combine(root,"game.zip");Zip(archive);
        string expected;using(var hash=SHA1.Create())using(var input=File.OpenRead(archive)) expected=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
        var progress=new Progress();
        XDefiantInstaller.VerifyArchive(archive,new FileInfo(archive).Length,expected,progress,CancellationToken.None);
        Check(progress.Values.Count>0 && progress.Values.Last().Fraction==.93,"verification phase progress");
        Reject(()=>XDefiantInstaller.VerifyArchive(archive,new FileInfo(archive).Length,"BAD",null,CancellationToken.None),"bad archive hash");
        Check(XDefiantInstaller.ValidateEntries(new[]{"XDefiant/XDefiant.exe","XDefiant/version.txt"},root)==1,"wrapped archive layout");
        Check(XDefiantInstaller.ValidateEntries(new[]{"XDefiant.exe","version.txt"},root)==0,"flat archive layout");
        foreach(var path in new[]{"../escape","C:/escape","/absolute","a/../../escape",".perseus-xdefiant/overwrite"})
            Reject(()=>XDefiantInstaller.ValidateEntries(new[]{path,"XDefiant.exe","version.txt"},root),"unsafe archive path");
        string destination=Path.Combine(root,"installed");Directory.CreateDirectory(destination);
        XDefiantInstaller.ExtractGame(destination,archive,progress,CancellationToken.None);
        Check(XDefiantInstaller.HasGame(destination),"native Windows tar extracts validated game fixture");
        Check(File.ReadAllText(Path.Combine(destination,"data/dummy.bin"))=="fixture game assets","extracted game data");
        Check(progress.Values.Any(value=>value.Path.StartsWith("Extracting XDefiant")),"extraction phase progress");
        BattleCatInstaller.InstallPackage(destination,clientZip,null,CancellationToken.None);
        BattleCatInstaller.ConfigureServer(Path.Combine(root,"settings"),"NEXARYSE");
        Check(BattleCatInstaller.Ready(destination),"extracted base plus official client fixture is ready");
        Check(File.Exists(Path.Combine(root,"settings/settings.json")),"official server setup complete");
        Check(XDefiantInstaller.DownloadSize(destination)==0,"complete install needs no download");
        Console.WriteLine("PASS: "+checks+" XDefiant transfer, pause/resume, verification, path, native extraction and combined setup checks. ZIP game fixture only; full 51.96 GB RAR and live play not tested.");
    }
    static int Main(string[] args){try{Run(args[0],args[1]).GetAwaiter().GetResult();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}
