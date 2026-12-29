using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

static class SteamWorkshopInstaller {
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","tools","steamcmd");
    const string Installer="https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip";
    internal static async Task Install(string id,string title,string kind,string folder,IProgress<ModCatalogInstaller.Status> progress,CancellationToken cancel) {
        if(String.IsNullOrWhiteSpace(id) || id.Length>20 || !id.All(Char.IsDigit))throw new IOException("Invalid Steam Workshop identifier.");
        Directory.CreateDirectory(Root);string executable=ModCatalogInstaller.At(Root,"steamcmd.exe");
        using(var lease=new FileStream(ModCatalogInstaller.At(Root,"download.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(!File.Exists(executable)) {
                if(progress!=null)progress.Report(new ModCatalogInstaller.Status(null,"Downloading Valve SteamCMD"));
                string zipPath=ModCatalogInstaller.At(Root,"steamcmd.zip");
                using(var response=await ModTransfer.Request(new Uri(Installer),System.Net.Http.HttpMethod.Get,null,cancel).ConfigureAwait(false))
                using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))using(var output=File.Create(zipPath)) {
                    var bytes=new byte[65536];long total=0;int count;
                    while((count=await input.ReadAsync(bytes,0,bytes.Length,cancel).ConfigureAwait(false))>0){total+=count;if(total>50L*1024*1024)throw new IOException("SteamCMD bootstrap is oversized.");await output.WriteAsync(bytes,0,count,cancel).ConfigureAwait(false);}
                }
                using(var zip=ZipFile.OpenRead(zipPath))foreach(var entry in zip.Entries) {
                    if(entry.FullName.EndsWith("/",StringComparison.Ordinal))continue;
                    string target=ModCatalogInstaller.At(Root,entry.FullName);if(entry.Length>100L*1024*1024)throw new IOException("SteamCMD bootstrap is oversized.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));using(var input=entry.Open())using(var output=File.Create(target))input.CopyTo(output);
                }
                File.Delete(zipPath);if(!File.Exists(executable))throw new IOException("SteamCMD bootstrap did not contain steamcmd.exe.");
            }
            string contentRoot=ModCatalogInstaller.At(Root,"workshop");Directory.CreateDirectory(contentRoot);
            string workshopLog=Path.Combine(Root,"logs","workshop_log.txt");long beforeLog=File.Exists(workshopLog)?new FileInfo(workshopLog).Length:0;
            var outputText=new StringBuilder();bool success=false;DateTime lastOutput=DateTime.UtcNow;
            var start=new ProcessStartInfo(executable,"+force_install_dir \""+contentRoot+"\" +login anonymous +workshop_download_item 311210 "+id+" validate +quit") {
                WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var process=new Process{StartInfo=start}) {
                DataReceivedEventHandler line=delegate(object sender,DataReceivedEventArgs e) {
                    if(e.Data==null)return;
                    lock(outputText){lastOutput=DateTime.UtcNow;if(outputText.Length>12000)outputText.Remove(0,6000);outputText.AppendLine(e.Data);if(e.Data.IndexOf("Success. Downloaded item "+id,StringComparison.OrdinalIgnoreCase)>=0)success=true;}
                    if(progress!=null)progress.Report(new ModCatalogInstaller.Status(null,"SteamCMD · "+e.Data.Substring(0,Math.Min(180,e.Data.Length))));
                };
                process.OutputDataReceived+=line;process.ErrorDataReceived+=line;
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                try {
                    while(!process.HasExited) {
                        cancel.ThrowIfCancellationRequested();bool stalled;lock(outputText)stalled=DateTime.UtcNow-lastOutput>TimeSpan.FromMinutes(10);
                        if(stalled)throw new IOException("SteamCMD stopped reporting progress. Retry the download.");
                        await Task.Delay(250,cancel).ConfigureAwait(false);
                    }
                    process.WaitForExit();
                    File.WriteAllText(ModCatalogInstaller.At(Root,"last-download.log"),"Exit code: "+process.ExitCode+Environment.NewLine+outputText.ToString());
                    if(!success && File.Exists(workshopLog)) {
                        using(var input=new FileStream(workshopLog,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
                            if(input.Length>=beforeLog)input.Position=beforeLog;
                            using(var reader=new StreamReader(input))success=reader.ReadToEnd().IndexOf("[AppID 311210] Download item "+id+" result : OK",StringComparison.Ordinal)>=0;
                        }
                    }
                    if(!success)throw new IOException("SteamCMD could not download this item anonymously. It may require game ownership or be unavailable. See its Steam Workshop page and the local SteamCMD log; PERSEUS does not bypass Steam access requirements.");
                }finally{if(!process.HasExited)process.Kill();}
            }
            string source=Path.Combine(contentRoot,"steamapps","workshop","content","311210",id);
            if(!Directory.Exists(source))source=Path.Combine(Root,"steamapps","workshop","content","311210",id);
            if(!Directory.Exists(source))throw new IOException("SteamCMD reported success but no Workshop content was found.");
            string manifest=Path.GetFullPath(Path.Combine(source,"..","..","..","appworkshop_311210.acf"));
            if(!File.Exists(manifest))throw new IOException("Steam's installed-item manifest is missing.");
            var installed=Regex.Match(File.ReadAllText(manifest),"\""+id+"\"\\s*\\{\\s*\"size\"\\s*\"([0-9]+)\"");long installedSize;
            if(!installed.Success || !Int64.TryParse(installed.Groups[1].Value,out installedSize) || installedSize<1 || ModCatalogInstaller.TreeFiles(source).Sum(file=>new FileInfo(file).Length)!=installedSize)throw new IOException("Steam's mod files do not match its installed-item manifest.");
            string name=id;string info=Path.Combine(source,"workshop.json");
            if(File.Exists(info) && new FileInfo(info).Length<1048576) {
                var data=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(info)) as System.Collections.Generic.Dictionary<string,object>;object value;
                if(data==null || !data.TryGetValue("PublisherID",out value) || Convert.ToString(value)!=id)throw new IOException("Unexpected Workshop item identity.");
                if(data.TryGetValue("FolderName",out value) && value is string && Regex.IsMatch((string)value,@"\A[A-Za-z0-9_-]{1,100}\z"))name=(string)value;
                if(data.TryGetValue("Type",out value) && ((value as string)=="map" || (value as string)=="mod"))kind=(string)value;
            }
            await Task.Run(()=>ModCatalogInstaller.RecordSteam("bo3",id,title,folder,source,(kind=="map"?"usermaps/":"mods/")+name,progress,cancel),cancel).ConfigureAwait(false);
        }
    }
}
