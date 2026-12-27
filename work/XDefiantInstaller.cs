using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

static class XDefiantInstaller {
    internal static readonly string[] ArchiveMirrors = {
        "https://ia601606.us.archive.org/6/items/xdefiant_20261012/XDefiant.rar",
        "https://ia801606.us.archive.org/6/items/xdefiant_20261012/XDefiant.rar"
    };
    internal const long ArchiveSize = 51957340856;
    internal const string ArchiveSha1 = "17A3C98A8D6D10148C89EB719A6409221367CAA6";
    internal static bool HasGame(string root) {
        try { BattleCatInstaller.ValidateGame(root); return true; }
        catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    internal static long DownloadSize(string root) { return (HasGame(root) ? 0 : ArchiveSize) + (BattleCatInstaller.Ready(root) ? 0 : BattleCatInstaller.PackageSize); }
    static void Report(IProgress<BlackOpsIIInstaller.InstallProgress> progress,string message,double fraction,long bytes=0,long network=0) {
        if(progress!=null) progress.Report(new BlackOpsIIInstaller.InstallProgress(bytes,ArchiveSize+BattleCatInstaller.PackageSize,network,0,0,message,fraction));
    }
    internal static string SafePath(string root,string relative,bool managedPath=false) {
        if (String.IsNullOrWhiteSpace(relative) || relative.IndexOfAny(new[] {':','\0','\r','\n'})>=0 || Path.IsPathRooted(relative))
            throw new InvalidDataException("Unsafe XDefiant archive path.");
        string[] pieces=relative.Replace('\\','/').Split('/');
        if(pieces.Any(piece=>piece==".." || piece=="." || (!managedPath && piece.StartsWith(".perseus",StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException("Unsafe XDefiant archive path.");
        string full=Path.GetFullPath(Path.Combine(root,relative));
        if(!full.StartsWith(Path.GetFullPath(root).TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsafe XDefiant archive path.");
        for(var current=new DirectoryInfo(Path.GetDirectoryName(full));current!=null;current=current.Parent)
            if(current.Exists && (current.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("XDefiant installation cannot use linked folders.");
        if(File.Exists(full) && (File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0) throw new IOException("XDefiant installation cannot replace linked files.");
        return full;
    }
    internal static Task DownloadArchive(string url,string path,long size,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        return DownloadFromMirrors(new[] {url},path,size,progress,cancel);
    }
    internal static async Task DownloadFromMirrors(string[] mirrors,string path,long size,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        if(mirrors==null || mirrors.Length==0) throw new ArgumentException("No XDefiant mirrors configured.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(var http=new HttpClient {Timeout=TimeSpan.FromMinutes(2)}) {
            for(int attempt=0;attempt<4;attempt++) {
                cancel.ThrowIfCancellationRequested();
                long have=File.Exists(path)?new FileInfo(path).Length:0;
                if(have==size) return;
                if(have>size) throw new InvalidDataException("The cached XDefiant archive is oversized. Remove that cache file before retrying.");
                try {
                    string url=mirrors[attempt%mirrors.Length];
                    using(var request=new HttpRequestMessage(HttpMethod.Get,url)) {
                        if(have>0) request.Headers.Range=new RangeHeaderValue(have,null);
                        using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel)) {
                            if((response.StatusCode==(HttpStatusCode)429 || response.StatusCode==HttpStatusCode.ServiceUnavailable) && attempt<3) {
                                var retry=response.Headers.RetryAfter;
                                TimeSpan wait=retry==null?TimeSpan.FromSeconds(30):retry.Delta??(retry.Date.HasValue?retry.Date.Value-DateTimeOffset.UtcNow:TimeSpan.FromSeconds(30));
                                if(wait<TimeSpan.Zero) wait=TimeSpan.Zero;
                                Report(progress,"XDefiant mirror is busy · waiting before retry",.90*have/size,have);
                                await Task.Delay(wait,cancel); continue;
                            }
                            response.EnsureSuccessStatusCode();
                            bool append=have>0 && response.StatusCode==HttpStatusCode.PartialContent;
                            if(response.StatusCode==HttpStatusCode.PartialContent) {
                                var range=response.Content.Headers.ContentRange;
                                if(range==null || range.From!=have || range.Length!=size) throw new InvalidDataException("XDefiant mirror returned an unexpected byte range.");
                            } else if(response.StatusCode!=HttpStatusCode.OK) throw new InvalidDataException("Unexpected XDefiant mirror response.");
                            if(!append) have=0;
                            if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=size-have)
                                throw new InvalidDataException("XDefiant mirror returned an unexpected file size.");
                            using(var source=await response.Content.ReadAsStreamAsync())
                            using(var output=new FileStream(path,append?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,1048576,true)) {
                                var buffer=new byte[1048576]; long network=0;
                                while(true) {
                                    int count;
                                    using(var idle=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                                        idle.CancelAfter(TimeSpan.FromSeconds(90));
                                        try { count=await source.ReadAsync(buffer,0,buffer.Length,idle.Token); }
                                        catch(OperationCanceledException) {cancel.ThrowIfCancellationRequested();throw new IOException("XDefiant download timed out; partial data is retained.");}
                                    }
                                    if(count==0) break;
                                    if(have+count>size) throw new InvalidDataException("XDefiant download exceeded its expected size.");
                                    await output.WriteAsync(buffer,0,count,cancel); have+=count; network+=count;
                                    Report(progress,String.Format(CultureInfo.InvariantCulture,"Downloading XDefiant · mirror {0}/{1} · {2:F2}/{3:F2} GiB",attempt%mirrors.Length+1,mirrors.Length,have/1073741824d,size/1073741824d),.90*have/size,have,network);
                                }
                            }
                            if(have!=size) throw new IOException("XDefiant download ended early; partial data is retained.");
                            return;
                        }
                    }
                } catch(HttpRequestException) {if(attempt==3) throw;}
                catch(InvalidDataException) {if(attempt==3) throw;}
                catch(IOException) {if(attempt==3) throw;}
                catch(TaskCanceledException) {cancel.ThrowIfCancellationRequested();if(attempt==3) throw;}
                await Task.Delay(500*(attempt+1),cancel);
            }
        }
    }
    internal static void VerifyArchive(string path,long size,string expected,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        using(var input=File.OpenRead(path)) using(var hash=SHA1.Create()) {
            if(input.Length!=size) throw new InvalidDataException("The XDefiant archive is incomplete.");
            var buffer=new byte[1048576]; long read=0; int count;
            while((count=input.Read(buffer,0,buffer.Length))>0) {
                cancel.ThrowIfCancellationRequested(); hash.TransformBlock(buffer,0,count,null,0); read+=count;
                Report(progress,"Verifying XDefiant archive",.90+.03*read/size,read);
            }
            hash.TransformFinalBlock(new byte[0],0,0);
            if(BitConverter.ToString(hash.Hash).Replace("-","")!=expected) throw new InvalidDataException("XDefiant archive checksum failed. The cached archive was preserved for inspection; remove it before downloading again.");
        }
    }
    static string Quote(string value) {
        if(value.IndexOfAny(new[]{'"','\r','\n'})>=0) throw new IOException("Unsupported archive path.");
        return "\""+value+"\"";
    }
    internal static List<string> RunTar(string arguments,Action<string> activity,CancellationToken cancel) {
        string tar=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"tar.exe");
        if(!File.Exists(tar)) throw new IOException("Windows tar.exe is required to extract the XDefiant RAR. Update Windows before retrying.");
        var lines=new List<string>(); var errors=new List<string>();
        using(var process=new Process {StartInfo=new ProcessStartInfo(tar,arguments) {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true}}) {
            process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e) {if(e.Data!=null) lock(lines) lines.Add(e.Data);};
            process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e) {if(e.Data!=null) {lock(errors) errors.Add(e.Data); if(activity!=null) activity(e.Data);}};
            process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
            using(var stopped=cancel.Register(delegate {try{if(!process.HasExited) process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})) {
            try {
                while(!process.WaitForExit(100)) cancel.ThrowIfCancellationRequested();
                process.WaitForExit(); cancel.ThrowIfCancellationRequested();
            } catch {try {if(!process.HasExited) process.Kill();}catch(InvalidOperationException){} throw;}
            if(process.ExitCode!=0) throw new IOException("Windows could not read/extract the XDefiant RAR. The cached archive is retained. " + String.Join(" ",errors.Take(3)));
            }
        }
        return lines;
    }
    internal static int ValidateEntries(IEnumerable<string> entries,string stage) {
        var paths=entries.Where(line=>!String.IsNullOrWhiteSpace(line)).Select(line=>line.Replace('\\','/').TrimEnd('/')).ToArray();
        if(paths.Length==0) throw new InvalidDataException("The XDefiant archive is empty.");
        foreach(var path in paths) SafePath(stage,path);
        if(paths.Contains("XDefiant.exe",StringComparer.OrdinalIgnoreCase) && paths.Contains("version.txt",StringComparer.OrdinalIgnoreCase)) return 0;
        string prefix=paths[0].Split('/')[0];
        if(paths.All(path=>path.Equals(prefix,StringComparison.OrdinalIgnoreCase) || path.StartsWith(prefix+"/",StringComparison.OrdinalIgnoreCase)) &&
            paths.Contains(prefix+"/XDefiant.exe",StringComparer.OrdinalIgnoreCase) && paths.Contains(prefix+"/version.txt",StringComparer.OrdinalIgnoreCase)) return 1;
        throw new InvalidDataException("The XDefiant archive has an unsupported game-folder layout.");
    }
    internal static void ExtractGame(string root,string archive,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        SafePath(root,"destination-check");
        string cache=Path.Combine(root,".perseus-xdefiant"); Directory.CreateDirectory(cache);
        string stage=Path.Combine(cache,"stage-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage);
        var moved=new List<string>();
        try {
            Report(progress,"Reading XDefiant archive",.93);
            var listing=RunTar("-tf "+Quote(archive),null,cancel); int strip=ValidateEntries(listing,stage);
            var verbose=RunTar("-tvf "+Quote(archive),null,cancel);
            if(verbose.Any(line=>line.Length>0 && line[0]!='-' && line[0]!='d')) throw new InvalidDataException("Linked or special archive entries are not supported.");
            int processed=0;
            RunTar("-xvf "+Quote(archive)+" -C "+Quote(stage)+" --strip-components "+strip+" --no-same-owner --no-same-permissions --no-acls --no-xattrs",delegate(string line) {
                int done=Interlocked.Increment(ref processed);
                Report(progress,"Extracting XDefiant · "+done+"/"+listing.Count+" entries",.93+.05*Math.Min(1d,(double)done/Math.Max(1,listing.Count)));
            },cancel);
            BattleCatInstaller.ValidateGame(stage);
            foreach(string item in Directory.GetFileSystemEntries(stage).OrderBy(path=>
                Path.GetFileName(path).Equals("version.txt",StringComparison.OrdinalIgnoreCase)?2:
                Path.GetFileName(path).Equals("XDefiant.exe",StringComparison.OrdinalIgnoreCase)?1:0)) {
                cancel.ThrowIfCancellationRequested(); string destination=SafePath(root,Path.GetFileName(item));
                if(File.Exists(destination) || Directory.Exists(destination)) throw new IOException("XDefiant destination contains conflicting files. Choose an empty game folder.");
                if(Directory.Exists(item)) Directory.Move(item,destination); else File.Move(item,destination);
                moved.Add(destination);
            }
        } catch {
            foreach(string item in Enumerable.Reverse(moved)) {
                string original=Path.Combine(stage,Path.GetFileName(item));
                if(Directory.Exists(item)) Directory.Move(item,original); else if(File.Exists(item)) File.Move(item,original);
            }
            throw;
        } finally {if(Directory.Exists(stage)) Directory.Delete(stage,true);}
    }
    sealed class ClientProgress : IProgress<BlackOpsIIInstaller.InstallProgress> {
        internal IProgress<BlackOpsIIInstaller.InstallProgress> Target;
        public void Report(BlackOpsIIInstaller.InstallProgress value) {
            XDefiantInstaller.Report(Target,"BattleCat · "+value.Path,.98+.02*(value.TotalBytes==0?0:(double)value.ReadyBytes/value.TotalBytes),value.ReadyBytes,value.NetworkBytes);
        }
    }
    internal static async Task Install(string root,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken cancel) {
        root=Path.GetFullPath(root); SafePath(root,"destination-check"); Directory.CreateDirectory(root);
        string cache=Path.Combine(root,".perseus-xdefiant");
        if(Directory.Exists(cache) && (File.GetAttributes(cache)&FileAttributes.ReparsePoint)!=0) throw new IOException("XDefiant cache cannot be a linked folder.");
        Directory.CreateDirectory(cache);
        string archive=Path.Combine(cache,"XDefiant.rar");
        if(File.Exists(archive) && (File.GetAttributes(archive)&FileAttributes.ReparsePoint)!=0) throw new IOException("XDefiant cache cannot be a linked file.");
        string lockPath=Path.Combine(cache,"install.lock");
        if(File.Exists(lockPath) && (File.GetAttributes(lockPath)&FileAttributes.ReparsePoint)!=0) throw new IOException("XDefiant lock cannot be a linked file.");
        using(var gate=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            if(!HasGame(root)) {
                if(Directory.GetFileSystemEntries(root).Any(path=>!Path.GetFileName(path).Equals(".perseus-xdefiant",StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("Choose an empty XDefiant folder, or a supported existing main_1963 installation. Existing files will not be overwritten.");
                string tarVersion=String.Join(" ",RunTar("--version",null,cancel));
                var match=System.Text.RegularExpressions.Regex.Match(tarVersion,@"libarchive\s+(\d+\.\d+\.\d+)");
                Version version;
                if(!match.Success || !Version.TryParse(match.Groups[1].Value,out version) || version<new Version(3,4,0))
                    throw new IOException("Update Windows before downloading: its tar.exe must support RAR5 (libarchive 3.4 or newer).");
                long cached=File.Exists(archive)?new FileInfo(archive).Length:0;
                if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<Math.Max(0,ArchiveSize-cached)+1073741824)
                    throw new IOException("Not enough space to download XDefiant. Additional space is also required for extraction.");
                await DownloadFromMirrors(ArchiveMirrors,archive,ArchiveSize,progress,cancel);
                try {await Task.Run(()=>VerifyArchive(archive,ArchiveSize,ArchiveSha1,progress,cancel),cancel);}
                catch(InvalidDataException ex) {
                    File.Move(archive,Path.Combine(cache,"XDefiant.invalid-"+Guid.NewGuid().ToString("N")+".rar"));
                    throw new InvalidDataException("XDefiant checksum verification failed. The invalid cache was moved aside; Retry downloads a fresh archive.",ex);
                }
                await Task.Run(()=>ExtractGame(root,archive,progress,cancel),cancel);
            }
            await BattleCatInstaller.Install(root,new ClientProgress {Target=progress},cancel);
            if(File.Exists(archive)) File.Delete(archive);
            Report(progress,"Game and BattleCat installed",1);
        }
    }
}
