using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Original resource bytes, external to the executable. The executable pins the
// archive and every file; downloaded content cannot change its own trust data.
static class LauncherContent {
    internal sealed class ContentFile { public string name {get;set;} public long size {get;set;} public string sha256 {get;set;} }
    internal sealed class ContentManifest {
        public string id {get;set;} public string url {get;set;} public long size {get;set;}
        public string sha256 {get;set;} public ContentFile[] files {get;set;}
    }
    static readonly ContentManifest Manifest = ReadManifest();
    static readonly string CacheBase = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","content");
    internal static string CacheDirectory { get { return Path.Combine(CacheBase,Manifest.id); } }
    static ContentManifest ReadManifest() {
        using(var stream=typeof(LauncherContent).Assembly.GetManifestResourceStream("LauncherContent.json"))
        using(var reader=new StreamReader(stream)) {
            var manifest=new JavaScriptSerializer().Deserialize<ContentManifest>(reader.ReadToEnd());
            if(manifest==null || !HashText(manifest.id) || !HashText(manifest.sha256) || manifest.size<1 || manifest.size>200L*1024*1024 ||
                manifest.files==null || manifest.files.Length<1 || manifest.files.Length>1000 ||
                manifest.files.Any(file=>file==null || !SafeName(file.name) || !HashText(file.sha256) || file.size<0 || file.size>100L*1024*1024) ||
                manifest.files.Select(file=>file.name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=manifest.files.Length)
                throw new InvalidDataException("Invalid launcher content manifest.");
            Uri url;
            if(!Uri.TryCreate(manifest.url,UriKind.Absolute,out url) || url.Scheme!="https" || url.Host!="github.com" ||
                !url.AbsolutePath.StartsWith("/NEXARYSE/PERSEUS/releases/download/",StringComparison.Ordinal) || url.UserInfo.Length!=0 || !url.IsDefaultPort)
                throw new InvalidDataException("Invalid launcher content source.");
            return manifest;
        }
    }
    static bool HashText(string value) { return Regex.IsMatch(value??"",@"\A[a-fA-F0-9]{64}\z"); }
    static bool SafeName(string value) { return Regex.IsMatch(value??"",@"\A[A-Za-z0-9][A-Za-z0-9._-]{0,160}\z") && !value.Contains(".."); }
    static string SafePath(string root,string name) {
        if(!SafeName(name))throw new InvalidDataException("Invalid content filename.");
        string path=Path.GetFullPath(Path.Combine(root,name));
        for(var parent=new DirectoryInfo(Path.GetDirectoryName(path));parent!=null;parent=parent.Parent)
            if(parent.Exists && (parent.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Content cache cannot use linked folders.");
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Content cache cannot use linked files.");
        return path;
    }
    internal static string FileHash(string path) {
        using(var sha=SHA256.Create())using(var input=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static bool Matches(string path,long size,string hash) { return File.Exists(path) && new FileInfo(path).Length==size && FileHash(path).Equals(hash,StringComparison.OrdinalIgnoreCase); }
    internal static bool Ready() {
        try { return Manifest.files.All(file=>Matches(SafePath(CacheDirectory,file.name),file.size,file.sha256)); }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static Stream Open(string name) {
        var embedded=typeof(LauncherContent).Assembly.GetManifestResourceStream(name);
        if(embedded!=null)return embedded;
        var file=Manifest.files.FirstOrDefault(item=>item.name==name);
        if(file==null)return null;
        string path=SafePath(CacheDirectory,name);
        if(!Matches(path,file.size,file.sha256))throw new IOException("Launcher content is missing or damaged. Restart PERSEUS to repair it: "+name);
        return File.OpenRead(path);
    }
    internal static void ImportArchive(string archive) { InstallArchive(archive,null); }
    static void InstallArchive(string archive,Action<int,string> progress) {
        if(!Matches(archive,Manifest.size,Manifest.sha256))throw new InvalidDataException("The launcher content archive failed verification.");
        Directory.CreateDirectory(CacheDirectory);
        using(var zip=ZipFile.OpenRead(archive)) {
            if(zip.Entries.Count!=Manifest.files.Length || zip.Entries.Select(entry=>entry.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=zip.Entries.Count ||
                zip.Entries.Any(entry=>!SafeName(entry.FullName) || !Manifest.files.Any(file=>file.name==entry.FullName && file.size==entry.Length)))
                throw new InvalidDataException("The archive contains unexpected launcher content.");
            int completed=0;
            foreach(var file in Manifest.files) {
                string destination=SafePath(CacheDirectory,file.name);
                if(!Matches(destination,file.size,file.sha256)) {
                    string stage=SafePath(CacheDirectory,file.name+".part");
                    try {
                        using(var input=zip.GetEntry(file.name).Open())using(var output=File.Create(stage)) {
                            var bytes=new byte[65536];long copied=0;int count;
                            while((count=input.Read(bytes,0,bytes.Length))>0){copied+=count;if(copied>file.size)throw new InvalidDataException("Oversized content file.");output.Write(bytes,0,count);}
                        }
                        if(!Matches(stage,file.size,file.sha256))throw new InvalidDataException("Content verification failed: "+file.name);
                        if(File.Exists(destination))File.Replace(stage,destination,null);else File.Move(stage,destination);
                    } finally { if(File.Exists(stage))File.Delete(stage); }
                }
                if(progress!=null)progress(++completed*100/Manifest.files.Length,"Preparing "+file.name);
            }
        }
    }
    static async Task Download(string destination,Action<int,string> progress,CancellationToken token) {
        Uri url=new Uri(Manifest.url);
        using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(15)}) {
            for(int redirect=0;redirect<5;redirect++) {
                if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo.Length!=0 || !new[]{"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}.Contains(url.Host))
                    throw new InvalidDataException("Unexpected content download location.");
                using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)) {
                    if((int)response.StatusCode>=300 && (int)response.StatusCode<400 && response.Headers.Location!=null){url=new Uri(url,response.Headers.Location);continue;}
                    response.EnsureSuccessStatusCode();
                    using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var output=File.Create(destination)) {
                        var bytes=new byte[65536];long received=0;int count;
                        while((count=await input.ReadAsync(bytes,0,bytes.Length,token).ConfigureAwait(false))>0){received+=count;if(received>Manifest.size)throw new InvalidDataException("Oversized content download.");await output.WriteAsync(bytes,0,count,token).ConfigureAwait(false);if(progress!=null)progress((int)(received*100/Manifest.size),"Downloading launcher content");}
                        if(received!=Manifest.size)throw new IOException("Content download ended early. Choose Retry.");
                    }
                    return;
                }
            }
            throw new IOException("Too many content download redirects.");
        }
    }
    internal static bool EnsureReady(bool offline) {
        if(Ready())return true;
        using(var dialog=new Form{Text="PERSEUS · Content setup",ClientSize=new Size(510,200),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Color.FromArgb(20,21,27),ForeColor=Color.White})
        using(var cancel=new CancellationTokenSource()) {
            var title=new Label{Text="Preparing PERSEUS",AutoSize=true,Location=new Point(24,20),Font=new Font("Segoe UI",14,FontStyle.Bold)};
            var status=new Label{Text="Artwork and client content is downloaded once, then cached offline.",Location=new Point(24,58),Size=new Size(462,48)};
            var meter=new ProgressBar{Location=new Point(24,111),Size=new Size(462,22)};
            var retry=new Button{Text="Retry",Location=new Point(298,153),Enabled=false};
            var close=new Button{Text="Cancel",Location=new Point(390,153)};
            dialog.Controls.AddRange(new Control[]{title,status,meter,retry,close});
            bool running=false,complete=false;
            Action<int,string> report=(percent,message)=>{
                if(dialog.IsDisposed || !dialog.IsHandleCreated)return;
                try {dialog.BeginInvoke(new Action(delegate{if(dialog.IsDisposed)return;meter.Value=Math.Max(0,Math.Min(100,percent));status.Text=message;}));}
                catch(InvalidOperationException) {}
            };
            Action run=async delegate {
                if(running)return;running=true;retry.Enabled=false;
                string download=null;
                try {
                    Directory.CreateDirectory(CacheBase);
                    using(var gate=new FileStream(SafePath(CacheBase,"setup.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                        if(!Ready()) {
                            string local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PERSEUS-content.zip");
                            if(File.Exists(local))await Task.Run(()=>InstallArchive(local,report));
                            else {
                                if(offline)throw new IOException("Content is not cached yet. Connect once, or place PERSEUS-content.zip beside the launcher.");
                                download=SafePath(CacheBase,"content-download.zip");
                                await Download(download,report,cancel.Token);
                                await Task.Run(()=>InstallArchive(download,report));
                            }
                        }
                    }
                    complete=Ready();if(!complete)throw new IOException("Content preparation did not complete.");
                    dialog.Close();
                } catch(OperationCanceledException) { if(!dialog.IsDisposed)dialog.Close(); }
                catch(Exception ex) { if(!dialog.IsDisposed){status.Text=ex.Message;retry.Enabled=true;} }
                finally {running=false;if(download!=null && File.Exists(download))try{File.Delete(download);}catch(IOException){}catch(UnauthorizedAccessException){} }
            };
            dialog.Shown+=delegate{run();};retry.Click+=delegate{run();};close.Click+=delegate{cancel.Cancel();dialog.Close();};
            dialog.FormClosing+=delegate{cancel.Cancel();};dialog.ShowDialog();return complete;
        }
    }
}
