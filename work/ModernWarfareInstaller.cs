using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

static class ModernWarfareInstaller {
    internal const string ArchiveUrl="http://194.156.89.66:27129/mw2019.zip";
    internal const string PendingFile=".perseus-mw2019-installing";
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string text,double fraction,long ready,long total,long network) {
        if(progress!=null)progress.Report(new BlackOpsIIInstaller.InstallProgress(ready,total,network,0,0,text,fraction));
    }
    internal static async Task Install(string folder,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        folder=Path.GetFullPath(folder);string pending=XDefiantInstaller.SafePath(folder,PendingFile,true);
        Directory.CreateDirectory(folder);
        if(File.Exists(Path.Combine(folder,ModernWarfareReloaded.GameExecutable)) && !File.Exists(pending)) {
            ModernWarfareReloaded.Prepare(folder);Report(progress,"Existing Modern Warfare installation linked",1,0,0,0);return;
        }
        string cache=XDefiantInstaller.SafePath(folder,".perseus-downloads/mw2019",true);Directory.CreateDirectory(cache);
        using(var gate=new FileStream(XDefiantInstaller.SafePath(cache,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        using(var http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false}) {Timeout=TimeSpan.FromMinutes(2)}) {
            cancel.ThrowIfCancellationRequested();File.WriteAllText(pending,"MW2019 installation in progress.");
            long size;string identity;
            using(var head=new HttpRequestMessage(HttpMethod.Head,ArchiveUrl))
            using(var response=await http.SendAsync(head,HttpCompletionOption.ResponseHeadersRead,cancel)) {
                response.EnsureSuccessStatusCode();size=response.Content.Headers.ContentLength??0;
                if(size<=0 || size>322122547200L)throw new InvalidDataException("Invalid MW2019 archive size.");
                identity=ArchiveUrl+"\n"+size+"\n"+response.Headers.ETag+"\n"+response.Content.Headers.LastModified;
            }
            string archive=XDefiantInstaller.SafePath(cache,"game.zip"),meta=XDefiantInstaller.SafePath(cache,"source.txt");
            if(File.Exists(archive) && (!File.Exists(meta) || File.ReadAllText(meta)!=identity))throw new InvalidDataException("The mirror changed since this partial download. Move the managed .perseus-downloads/mw2019 cache aside before retrying.");
            File.WriteAllText(meta,identity);
            long have=File.Exists(archive)?new FileInfo(archive).Length:0,network=0;
            if(have>size)throw new InvalidDataException("Oversized MW2019 partial archive.");
            if(have<size) {
                long needed=checked(size-have+107374182400L);
                if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<needed)throw new IOException("Choose a drive with at least "+Math.Ceiling(needed/1073741824d)+" GiB free for download and extraction.");
                using(var request=new HttpRequestMessage(HttpMethod.Get,ArchiveUrl)) {
                    request.Headers.ExpectContinue=false;if(have>0)request.Headers.Range=new RangeHeaderValue(have,null);
                    using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel)) {
                        response.EnsureSuccessStatusCode();bool append=have>0 && response.StatusCode==HttpStatusCode.PartialContent;
                        if(response.StatusCode==HttpStatusCode.PartialContent) {
                            var range=response.Content.Headers.ContentRange;
                            if(range==null || range.From!=have || range.Length!=size)throw new InvalidDataException("Invalid MW2019 resume range.");
                        }else if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("Unexpected MW2019 mirror response.");
                        if(!append)have=0;
                        if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=size-have)throw new InvalidDataException("MW2019 download size changed.");
                        using(var input=await response.Content.ReadAsStreamAsync())
                        using(var output=new FileStream(archive,append?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,1048576,true)) {
                            byte[] buffer=new byte[1048576];
                            while(true) {
                                int count;
                                using(var idle=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                                    idle.CancelAfter(TimeSpan.FromSeconds(90));
                                    try {count=await input.ReadAsync(buffer,0,buffer.Length,idle.Token);}catch(OperationCanceledException){cancel.ThrowIfCancellationRequested();throw new IOException("Download timed out. Retry resumes the partial archive.");}
                                }
                                if(count==0)break;if(have+count>size)throw new InvalidDataException("MW2019 download exceeded expected size.");
                                await output.WriteAsync(buffer,0,count,cancel);have+=count;network+=count;
                                Report(progress,"Downloading Modern Warfare (2019)",.8*have/size,have,size,network);
                            }
                        }
                    }
                }
                if(have!=size)throw new IOException("MW2019 download ended early. Retry resumes it.");
            }
            await Task.Run(()=>Extract(folder,archive,progress,cancel,network),cancel);
            cancel.ThrowIfCancellationRequested();ModernWarfareReloaded.ValidateGame(folder);ModernWarfareReloaded.Prepare(folder);
            File.Delete(pending);File.Delete(archive);File.Delete(meta);
            Report(progress,"Modern Warfare (2019) and CoD Reloaded installed",1,size,size,network);
        }
    }
    internal static void Extract(string folder,string archive,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel,long network=0) {
        using(var zip=ZipFile.OpenRead(archive)) {
            var matches=zip.Entries.Where(entry=>entry.FullName.Replace('\\','/').Split('/').Last().Equals(ModernWarfareReloaded.GameExecutable,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Archive must contain one supported MW2019 executable.");
            string executable=matches[0].FullName.Replace('\\','/'),prefix=executable.Substring(0,executable.Length-ModernWarfareReloaded.GameExecutable.Length);
            var entries=new List<Tuple<ZipArchiveEntry,string>>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
            foreach(var entry in zip.Entries) {
                cancel.ThrowIfCancellationRequested();string name=entry.FullName.Replace('\\','/');if(name.Length==0)continue;
                XDefiantInstaller.SafePath(folder,name.TrimEnd('/'));
                if(((entry.ExternalAttributes>>16)&0xf000)==0xa000 || (entry.ExternalAttributes&0x400)!=0)throw new InvalidDataException("Linked ZIP entries are not allowed.");
                if(!name.StartsWith(prefix,StringComparison.Ordinal))continue;
                string relative=name.Substring(prefix.Length);if(relative.Length==0)continue;
                string target=XDefiantInstaller.SafePath(folder,relative.TrimEnd('/'));
                if(!names.Add(target))throw new InvalidDataException("Duplicate archive path.");if(name.EndsWith("/"))continue;
                total=checked(total+entry.Length);if(total>536870912000L)throw new InvalidDataException("MW2019 archive is oversized.");
                entries.Add(Tuple.Create(entry,relative));
            }
            if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace<total+1073741824)throw new IOException("Not enough space to extract MW2019.");
            long done=0;
            foreach(var pair in entries) {
                cancel.ThrowIfCancellationRequested();string target=XDefiantInstaller.SafePath(folder,pair.Item2);
                bool profile=pair.Item2.Split('/').Any(part=>new[] {"players","profiles","saves"}.Contains(part,StringComparer.OrdinalIgnoreCase));
                if(!(profile && File.Exists(target))) {
                    Directory.CreateDirectory(Path.GetDirectoryName(target));string temp=XDefiantInstaller.SafePath(folder,pair.Item2+".perseus-part");
                    try {
                        using(var input=pair.Item1.Open())using(var output=File.Create(temp)) {
                            byte[] buffer=new byte[1048576];long written=0;int count;
                            while((count=input.Read(buffer,0,buffer.Length))>0) {
                                cancel.ThrowIfCancellationRequested();written+=count;if(written>pair.Item1.Length)throw new InvalidDataException("Invalid ZIP entry size.");
                                output.Write(buffer,0,count);Report(progress,"Extracting "+pair.Item2,.8+.18*(done+written)/Math.Max(1,total),done+written,total,network);
                            }
                            if(written!=pair.Item1.Length)throw new InvalidDataException("Incomplete ZIP entry.");
                        }
                        XDefiantInstaller.SafePath(folder,pair.Item2);if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
                    }finally {if(File.Exists(temp))File.Delete(temp);}
                }
                done+=pair.Item1.Length;Report(progress,"Extracting "+pair.Item2,.8+.18*done/Math.Max(1,total),done,total,network);
            }
        }
    }
}
