using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class ModCatalogInstaller {
    internal sealed class Blob {public long Size;public string Hash;public string[] Links;}
    internal sealed class ItemFile {public string Root,Path,Hash,Member;public long Size;public int Archive=-1;public Blob Download;}
    internal sealed class Plan {public string Id,Title,Version,Game;public bool ComingSoon,ChangesGameFiles;public List<Blob> Archives=new List<Blob>();public List<ItemFile> Files=new List<ItemFile>();}
    internal sealed class OwnedFile {public string root{get;set;}public string path{get;set;}public long size{get;set;}public string hash{get;set;}public string originalSha256{get;set;}}
    internal sealed class Record {public string id{get;set;}public string game{get;set;}public string title{get;set;}public string version{get;set;}public string remoteVersion{get;set;}public string gameFolder{get;set;}public bool complete{get;set;}public List<OwnedFile> files{get;set;}}
    internal sealed class Status {public double? Fraction;public string Message;public Status(double? fraction,string message){Fraction=fraction;Message=message;}}
    static readonly string Base=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","mods");
    internal static void Slug(string value) {if(!Regex.IsMatch(value??"",@"\A[a-zA-Z0-9][a-zA-Z0-9_-]{0,99}\z"))throw new InvalidDataException("Invalid mod identifier.");}
    internal static void Relative(string path) {
        if(String.IsNullOrWhiteSpace(path) || path.Length>220 || path.IndexOf('\\')>=0 || path.StartsWith("/",StringComparison.Ordinal))throw new InvalidDataException("Invalid mod path.");
        foreach(string part in path.Split('/')) {
            if(part.Length==0 || part=="." || part==".." || part.EndsWith(".",StringComparison.Ordinal) || part.EndsWith(" ",StringComparison.Ordinal) ||
                part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0 || Regex.IsMatch(part,@"\A(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?:\.|\z)",RegexOptions.IgnoreCase))throw new InvalidDataException("Unsafe mod path.");
        }
    }
    internal static void CheckPath(string path) {
        for(var dir=new DirectoryInfo(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));dir!=null;dir=dir.Parent)
            if(dir.Exists && (dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Mods cannot write through linked folders.");
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Mods cannot replace linked files.");
    }
    internal static string At(string root,string relative) {Relative(relative);string full=System.IO.Path.GetFullPath(System.IO.Path.Combine(root,relative.Replace('/',System.IO.Path.DirectorySeparatorChar)));CheckPath(full);return full;}
    internal static string DirectoryFor(string game,string id) {Slug(game);Slug(id);return System.IO.Path.Combine(Base,game,id);}
    static Dictionary<string,object> Object(object value){var data=value as Dictionary<string,object>;if(data==null)throw new InvalidDataException("Invalid mod metadata.");return data;}
    static string Text(Dictionary<string,object> data,string key){object value;return data.TryGetValue(key,out value)?value as string??"":"";}
    static long Number(Dictionary<string,object> data,string key){object value;if(!data.TryGetValue(key,out value) || !(value is int || value is long))throw new InvalidDataException("Missing mod size.");long size=Convert.ToInt64(value);if(size<0 || size>300L*1024*1024*1024)throw new InvalidDataException("Invalid mod size.");return size;}
    static bool Flag(Dictionary<string,object> data,string key){object value;return data.TryGetValue(key,out value) && value is bool && (bool)value;}
    static Blob ReadBlob(Dictionary<string,object> data,string game,string id) {
        string hash=Text(data,"hash");if(!Regex.IsMatch(hash,@"\A[A-F0-9]{16}\z"))throw new InvalidDataException("Mod checksum missing.");
        object parts;string url=Text(data,"url");string[] links;
        if(data.TryGetValue("parts",out parts)) {
            var list=parts as object[];if(url.Length!=0 || list==null || list.Length<2 || list.Length>100)throw new InvalidDataException("Invalid split mod download.");
            links=list.Select(value=>value as string??"").ToArray();
        }else links=new[]{url};
        foreach(string link in links)ModTransfer.Sources(link,game,id);
        return new Blob{Hash=hash,Size=Number(data,"size"),Links=links};
    }
    internal static Plan Parse(string game,string id,string json) {
        Slug(game);Slug(id);var data=Object(new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(json));object wrapped;
        if(data.TryGetValue("item",out wrapped))data=Object(wrapped);
        if(Text(data,"id")!=id)throw new InvalidDataException("Unexpected mod identity.");
        var plan=new Plan{Game=game,Id=id,Title=Text(data,"title"),Version=Text(data,"version"),ComingSoon=Flag(data,"comingSoon"),ChangesGameFiles=Flag(data,"changesGameFiles")};
        object value;if(data.TryGetValue("archives",out value))foreach(var archive in value as object[]??new object[0])plan.Archives.Add(ReadBlob(Object(archive),game,id));
        if(!data.TryGetValue("files",out value) || !(value is object[]))throw new InvalidDataException("Mod file manifest missing.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in (object[])value) {
            var file=Object(item);string root=Text(file,"root"),path=Text(file,"path");
            if(root.Length==0)root=new[]{"waw","bo1","mw3","bo2"}.Contains(game)?"storage":"game";
            if(root!="game" && !(root=="storage" && new[]{"waw","bo1","mw3","bo2"}.Contains(game)))throw new InvalidDataException("Unsupported mod destination root.");
            Relative(path);if(!seen.Add(root+":"+path))throw new InvalidDataException("Duplicate mod destination.");
            if(new[]{"players","profiles","save","saves",".perseus-clients"}.Contains(path.Split('/')[0],StringComparer.OrdinalIgnoreCase))throw new InvalidDataException("Mods cannot modify player profiles or managed clients.");
            string hash=Text(file,"hash");if(!Regex.IsMatch(hash,@"\A[A-F0-9]{16}\z"))throw new InvalidDataException("Mod file checksum missing.");
            var entry=new ItemFile{Root=root,Path=path,Size=Number(file,"size"),Hash=hash};
            object archiveIndex;if(file.TryGetValue("archive",out archiveIndex)) {
                if(file.ContainsKey("url") || file.ContainsKey("parts"))throw new InvalidDataException("Ambiguous mod archive source.");
                if(!(archiveIndex is int) || (int)archiveIndex<0 || (int)archiveIndex>=plan.Archives.Count)throw new InvalidDataException("Invalid mod archive reference.");
                entry.Archive=(int)archiveIndex;entry.Member=Text(file,"member");Relative(entry.Member);
            }else entry.Download=ReadBlob(file,game,id);
            plan.Files.Add(entry);
        }
        if(plan.Files.Count>50000)throw new InvalidDataException("Mod manifest is too large.");
        return plan;
    }
    internal static Record Read(string game,string id,string gameFolder) {
        string directory=DirectoryFor(game,id);var installed=LoadRecord(At(directory,"installed.json"),game,id,gameFolder);
        var pending=LoadRecord(At(directory,"installing.json"),game,id,gameFolder);
        if(pending==null)return installed;
        if(installed!=null)foreach(var file in installed.files)if(!pending.files.Any(entry=>entry.root==file.root && entry.path.Equals(file.path,StringComparison.OrdinalIgnoreCase)))pending.files.Add(file);
        pending.complete=false;return pending;
    }
    static Record LoadRecord(string file,string game,string id,string gameFolder) {
        if(!File.Exists(file))return null;
        try {
            if(new FileInfo(file).Length>16777216)return null;
            var record=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Record>(File.ReadAllText(file));
            if(record==null || record.game!=game || record.id!=id || record.files==null || record.files.Count>50000 || !String.Equals(record.gameFolder,System.IO.Path.GetFullPath(gameFolder),StringComparison.OrdinalIgnoreCase))return null;
            foreach(var entry in record.files){if(entry==null || (entry.root!="game" && entry.root!="storage") || entry.size<0 || !Regex.IsMatch(entry.hash??"",@"\A(?:[A-Fa-f0-9]{16}|[A-Fa-f0-9]{64})\z"))return null;Relative(entry.path);}
            return record;
        }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
    }
    internal static IEnumerable<Record> Records(string game,string gameFolder) {
        Slug(game);string root=System.IO.Path.Combine(Base,game);if(!Directory.Exists(root))yield break;
        foreach(string directory in Directory.GetDirectories(root)) {Record record=null;try{record=Read(game,System.IO.Path.GetFileName(directory),gameFolder);}catch(IOException){}catch(UnauthorizedAccessException){}if(record!=null)yield return record;}
    }
    static void Save(string directory,string name,Record record) {
        Directory.CreateDirectory(directory);string path=At(directory,name),stage=At(directory,name+".part");
        File.WriteAllText(stage,new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(record));
        if(File.Exists(path))File.Replace(stage,path,null);else File.Move(stage,path);
    }
    internal static void SetRemoteVersion(string game,string id,string gameFolder,string version) {
        string directory=DirectoryFor(game,id);
        using(var lease=new FileStream(At(directory,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            var record=Read(game,id,gameFolder);if(record==null || !record.complete)throw new IOException("The installed mod receipt is incomplete.");
            record.remoteVersion=version;Save(directory,"installed.json",record);
        }
    }
    internal static bool Matches(string path,OwnedFile file,CancellationToken cancel) {
        if(file.hash!=null && file.hash.Length==64)return File.Exists(path) && new FileInfo(path).Length==file.size && LauncherContent.FileHash(path).Equals(file.hash,StringComparison.OrdinalIgnoreCase);
        return BlackOpsIIInstaller.ModHashMatches(path,file.size,file.hash,cancel);
    }
    static string Resolve(Dictionary<string,string> roots,string root,string path) {string folder;if(!roots.TryGetValue(root,out folder))throw new InvalidDataException("Unsupported mod root.");return At(folder,path);}
    internal static async Task Install(Plan plan,string gameFolder,Dictionary<string,string> roots,HashSet<string> protectedPaths,IProgress<Status> progress,CancellationToken cancel) {
        if(plan.ComingSoon || plan.Files.Count==0)throw new IOException("This mod is not available to install yet.");
        string directory=DirectoryFor(plan.Game,plan.Id);CheckPath(At(directory,"install.lock"));Directory.CreateDirectory(directory);
        using(var lease=new FileStream(At(directory,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
            var old=Read(plan.Game,plan.Id,gameFolder);var others=Records(plan.Game,gameFolder).Where(other=>other.id!=plan.Id).SelectMany(other=>other.files).Select(file=>file.root+":"+file.path).ToArray();
            foreach(var file in plan.Files) {
                Resolve(roots,file.Root,file.Path);
                if((file.Root=="game" && protectedPaths.Contains(file.Path)) || others.Contains(file.Root+":"+file.Path,StringComparer.OrdinalIgnoreCase))throw new IOException("This mod conflicts with a managed game/client file or another installed mod: "+file.Path);
            }
            var record=new Record{id=plan.Id,game=plan.Game,title=plan.Title,version=plan.Version,remoteVersion=plan.Version,gameFolder=System.IO.Path.GetFullPath(gameFolder),complete=false,files=new List<OwnedFile>()};
            string pending=At(directory,"installing.json");Record previous=old;
            if(File.Exists(pending))try{var candidate=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Record>(File.ReadAllText(pending));if(candidate!=null && candidate.files!=null && candidate.gameFolder==record.gameFolder && candidate.id==plan.Id && candidate.game==plan.Game){if(old!=null)foreach(var file in old.files)if(!candidate.files.Any(entry=>entry.root==file.root && entry.path.Equals(file.path,StringComparison.OrdinalIgnoreCase)))candidate.files.Add(file);previous=candidate;}}catch(ArgumentException){}catch(InvalidOperationException){}
            var blobs=plan.Archives.Concat(plan.Files.Where(file=>file.Download!=null).Select(file=>file.Download)).GroupBy(blob=>blob.Hash+":"+blob.Size).Select(group=>group.First()).ToArray();
            long total=blobs.Sum(blob=>blob.Size),done=0;
            foreach(var blob in blobs) {
                long before=done;string path=At(directory,"cache/"+blob.Hash+".blob");
                await ModTransfer.Download(blob,path,plan.Game,plan.Id,(bytes,message)=>{if(progress!=null)progress.Report(new Status(total==0?.7:.7*(before+bytes)/total,message));},cancel).ConfigureAwait(false);done+=blob.Size;
            }
            long size=plan.Files.Sum(file=>file.Size),installed=0;
            foreach(var file in plan.Files) {
                cancel.ThrowIfCancellationRequested();string target=Resolve(roots,file.Root,file.Path);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
                var owned=new OwnedFile{root=file.Root,path=file.Path,size=file.Size,hash=file.Hash};
                var previousFile=previous==null?null:previous.files.FirstOrDefault(entry=>entry.root==file.Root && entry.path.Equals(file.Path,StringComparison.OrdinalIgnoreCase));
                if(previousFile!=null)owned.originalSha256=previousFile.originalSha256;
                string backup=At(directory,"original/"+file.Root+"/"+file.Path);
                if(File.Exists(target) && String.IsNullOrEmpty(owned.originalSha256) && previousFile==null) {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup));File.Copy(target,backup,true);owned.originalSha256=LauncherContent.FileHash(backup);
                }
                record.files.Add(owned);Save(directory,"installing.json",record);
                if(!Matches(target,owned,cancel)) {
                    string stage=target+".perseus-mod-part";CheckPath(stage);
                    try {
                        if(file.Archive>=0) {
                            using(var zip=ZipFile.OpenRead(At(directory,"cache/"+plan.Archives[file.Archive].Hash+".blob"))) {
                                var entries=zip.Entries.Where(entry=>entry.FullName==file.Member).ToArray();
                                if(entries.Length!=1 || entries[0].Length!=file.Size)throw new InvalidDataException("The mod archive does not match its file manifest: "+file.Path);
                                using(var input=entries[0].Open())using(var output=File.Create(stage)) {var bytes=new byte[131072];long copied=0;int count;while((count=input.Read(bytes,0,bytes.Length))>0){cancel.ThrowIfCancellationRequested();copied+=count;if(copied>file.Size)throw new InvalidDataException("Oversized mod archive member.");output.Write(bytes,0,count);}}
                            }
                        } else File.Copy(At(directory,"cache/"+file.Hash+".blob"),stage,true);
                        if(!Matches(stage,owned,cancel))throw new InvalidDataException("Extracted mod file failed verification: "+file.Path);
                        if(File.Exists(target))File.Replace(stage,target,null);else File.Move(stage,target);
                    }finally{if(File.Exists(stage))File.Delete(stage);}
                }
                installed+=file.Size;if(progress!=null)progress.Report(new Status(.7+.3*installed/Math.Max(1,size),"Installing "+file.Path));
            }
            if(old!=null)foreach(var retired in old.files.Where(entry=>!record.files.Any(file=>file.root==entry.root && file.path.Equals(entry.path,StringComparison.OrdinalIgnoreCase))))Retire(directory,roots,retired,cancel);
            record.complete=true;Save(directory,"installed.json",record);if(File.Exists(pending))File.Delete(pending);
            foreach(var blob in blobs){string path=At(directory,"cache/"+blob.Hash+".blob");if(File.Exists(path))File.Delete(path);}
            if(progress!=null)progress.Report(new Status(1,"Mod installed and verified"));
        }
    }
    static bool Retire(string directory,Dictionary<string,string> roots,OwnedFile file,CancellationToken cancel) {
        string target=Resolve(roots,file.root,file.path);if(!File.Exists(target))return true;
        if(!Matches(target,file,cancel))return !String.IsNullOrEmpty(file.originalSha256) && LauncherContent.FileHash(target).Equals(file.originalSha256,StringComparison.OrdinalIgnoreCase);
        string backup=At(directory,"original/"+file.root+"/"+file.path);
        if(!String.IsNullOrEmpty(file.originalSha256)) {
            if(!File.Exists(backup) || LauncherContent.FileHash(backup)!=file.originalSha256)throw new IOException("Original mod backup is missing or changed; existing files were preserved.");
            File.Copy(backup,target,true);
        } else File.Delete(target);
        string root=roots[file.root];var parent=new DirectoryInfo(System.IO.Path.GetDirectoryName(target));
        while(parent!=null && !parent.FullName.Equals(root,StringComparison.OrdinalIgnoreCase) && parent.Exists && parent.GetFileSystemInfos().Length==0){var next=parent.Parent;parent.Delete();parent=next;}
        return true;
    }
    internal static void Uninstall(Record record,Dictionary<string,string> roots,CancellationToken cancel) {
        string directory=DirectoryFor(record.game,record.id);bool changed=false;
        using(var lease=new FileStream(At(directory,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
        foreach(var file in record.files){cancel.ThrowIfCancellationRequested();if(!Retire(directory,roots,file,cancel))changed=true;}
        if(changed)throw new IOException("Changed mod files were preserved. Review them before removing the installed record.");
        string receipt=At(directory,"installed.json");if(File.Exists(receipt))File.Delete(receipt);
        string pending=At(directory,"installing.json");if(File.Exists(pending))File.Delete(pending);
        }
    }
    internal static void RecordSteam(string game,string id,string title,string gameFolder,string source,string destination,IProgress<Status> progress,CancellationToken cancel) {
        RecordFiles(game,id,title,gameFolder,gameFolder,"game",source,destination,progress,cancel);
    }
    internal static void RecordFiles(string game,string id,string title,string gameFolder,string targetRoot,string rootName,string source,string destination,IProgress<Status> progress,CancellationToken cancel) {
        string directory=DirectoryFor(game,id);Directory.CreateDirectory(directory);
        using(var lease=new FileStream(At(directory,"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
        var files=new List<OwnedFile>();var prior=Read(game,id,gameFolder);
        string pending=At(directory,"installing.json");
        if(File.Exists(pending)) {
            var partial=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Record>(File.ReadAllText(pending));
            if(partial!=null && partial.files!=null && partial.game==game && partial.id==id && partial.gameFolder==System.IO.Path.GetFullPath(gameFolder)) {
                if(prior!=null)foreach(var file in prior.files)if(!partial.files.Any(entry=>entry.root==file.root && entry.path.Equals(file.path,StringComparison.OrdinalIgnoreCase)))partial.files.Add(file);
                prior=partial;
            }
        }
        var all=TreeFiles(source).ToArray();if(all.Length==0)throw new IOException("The mod source contains no files.");
        var record=new Record{game=game,id=id,title=title,gameFolder=System.IO.Path.GetFullPath(gameFolder),complete=false,files=files,version=""};
        var others=Records(game,gameFolder).Where(entry=>entry.id!=id).SelectMany(entry=>entry.files).ToArray();
        int done=0;
        foreach(string file in all) {
            cancel.ThrowIfCancellationRequested();CheckPath(file);string relative=file.Substring(source.TrimEnd('\\').Length+1).Replace('\\','/');Relative(relative);
            string path=destination+"/"+relative,target=At(targetRoot,path);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
            if(others.Any(entry=>entry.root==rootName && entry.path.Equals(path,StringComparison.OrdinalIgnoreCase)))throw new IOException("This import conflicts with another managed mod.");
            var owned=new OwnedFile{root=rootName,path=path,size=new FileInfo(file).Length,hash=LauncherContent.FileHash(file)};
            var old=prior==null?null:prior.files.FirstOrDefault(entry=>entry.path.Equals(path,StringComparison.OrdinalIgnoreCase));if(old!=null)owned.originalSha256=old.originalSha256;
            if(File.Exists(target) && old==null){string backup=At(directory,"original/"+rootName+"/"+path);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup));File.Copy(target,backup,true);owned.originalSha256=LauncherContent.FileHash(backup);}
            files.Add(owned);Save(directory,"installing.json",record);
            if(!Matches(target,owned,cancel)){string temp=target+".perseus-mod-part";CheckPath(temp);File.Copy(file,temp,true);if(!Matches(temp,owned,cancel))throw new IOException("Workshop copy failed verification.");if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}
            if(progress!=null)progress.Report(new Status(.7+.3*++done/all.Length,"Copying mod content"));
        }
        if(prior!=null)foreach(var old in prior.files.Where(entry=>!files.Any(file=>file.path.Equals(entry.path,StringComparison.OrdinalIgnoreCase))))Retire(directory,new Dictionary<string,string>{{rootName,targetRoot}},old,cancel);
        record.complete=true;Save(directory,"installed.json",record);if(File.Exists(pending))File.Delete(pending);
        }
    }
    internal static IEnumerable<string> TreeFiles(string root) {
        var pending=new Stack<string>();pending.Push(root);
        while(pending.Count>0){string directory=pending.Pop();CheckPath(System.IO.Path.Combine(directory,"probe"));foreach(string file in Directory.GetFiles(directory)){CheckPath(file);yield return file;}foreach(string child in Directory.GetDirectories(directory))pending.Push(child);}
    }
}
