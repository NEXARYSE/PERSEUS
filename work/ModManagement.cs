using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    static readonly HttpClient ModCatalogClient=new HttpClient{Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=16777216};
    static async Task<string> FetchModCatalog(string path) {
        if(!path.StartsWith("/v1/",StringComparison.Ordinal))throw new ArgumentException("Invalid mod catalog request.");
        Exception failure=null;
        foreach(string domain in new[]{"workshop.cbservers.dev","workshop.cbservers.xyz"})try {
            return await ModCatalogClient.GetStringAsync("https://"+domain+path);
        }catch(HttpRequestException ex){failure=ex;}catch(TaskCanceledException ex){failure=ex;}
        throw new IOException("Could not reach the CB mod catalog.",failure);
    }
    Dictionary<string,string> ModRoots(CatalogGame game) {
        var roots=new Dictionary<string,string>{{"game",Path.GetFullPath(CatalogFolder(game))}};
        string storage=game.Id=="waw"?"t4":game.Id=="bo1"?"t5":game.Id=="mw3"?"iw5":game.Id=="bo2"?"t6":null;
        if(storage!=null)roots.Add("storage",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Plutonium","storage",storage));
        return roots;
    }
    static bool ModFlag(Dictionary<string,object> item,string name) {object value;return item.TryGetValue(name,out value) && value is bool && (bool)value;}
    static bool CanImportMods(CatalogGame game) {return !new[]{"cod1","coduo","cod2"}.Contains(game.Id);}
    ModCatalogInstaller.Record[] ManagedModRecords(CatalogGame game) {
        if(!CatalogReady(game))return new ModCatalogInstaller.Record[0];
        try{return ModCatalogInstaller.Records(game.Id,CatalogFolder(game)).ToArray();}catch(IOException){return new ModCatalogInstaller.Record[0];}catch(UnauthorizedAccessException){return new ModCatalogInstaller.Record[0];}
    }
    void ShowManagedMods(CatalogGame game) {
        var indicators=new List<Tuple<ModCatalogInstaller.Record,Button>>();
        foreach(var record in ManagedModRecords(game)) {
            var entry=record;var box=Box(record.title,"Managed by PERSEUS · "+(record.complete?"Installed":"Incomplete")+(String.IsNullOrEmpty(record.version)?"":" · "+record.version));
            if(!record.id.StartsWith("import_",StringComparison.Ordinal)) {
                var update=Action("Check updates / repair",delegate{OpenWorkshopCard(game,entry.id,entry.title,game.Id=="bo3");},true);update.Enabled=!Offline;box.Controls.Add(update);indicators.Add(Tuple.Create(entry,(Button)update));
            }
            box.Controls.Add(Action("Browse files",delegate {
                try {var roots=ModRoots(game);var first=entry.files.FirstOrDefault();string folder=first==null?CatalogFolder(game):Path.GetDirectoryName(ModCatalogInstaller.At(roots[first.root],first.path));if(Directory.Exists(folder))OpenTarget(folder);}
                catch(Exception ex){Error("Could not open the mod folder.",ex);}
            }));
            box.Controls.Add(Action("Uninstall",delegate {
                try{EnsureCodStopped(game);}catch(Exception ex){Error("Close the game before removing mods.",ex);return;}
                if(RunModJob("Uninstall "+entry.title,(progress,cancel)=>Task.Run(()=>ModCatalogInstaller.Uninstall(entry,ModRoots(game),cancel),cancel)))ShowPage();
            }));
            Pages.Controls.Add(box);
        }
        if(!Offline && indicators.Count>0)RefreshModUpdateIndicators(game,indicators);
    }
    async void RefreshModUpdateIndicators(CatalogGame game,List<Tuple<ModCatalogInstaller.Record,Button>> indicators) {
        try {
            for(int start=0;start<indicators.Count;start+=50) {
                var batch=indicators.Skip(start).Take(50).ToArray();
                string json=await FetchModCatalog("/v1/updated?archives=1&game="+game.Id+"&ids="+Uri.EscapeDataString(String.Join(",",batch.Select(entry=>entry.Item1.id))));
                var versions=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;if(versions==null)continue;
                foreach(var entry in batch) {
                    if(entry.Item2.IsDisposed)continue;object value;if(!versions.TryGetValue(entry.Item1.id,out value))continue;
                    string remote=Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture),local=entry.Item1.remoteVersion??entry.Item1.version;
                    if(!String.IsNullOrEmpty(local) && !String.IsNullOrEmpty(remote) && remote!=local)entry.Item2.Text="Update available";
                }
            }
        }catch(Exception ex){WriteLog("Mod update check unavailable: "+ex.GetType().Name);}
    }
    bool CanImportMod(CatalogGame game) {
        if(!CanImportMods(game)){Error("This client supports catalog installations only.",null);return false;}
        if(!CatalogReady(game)){ShowCatalogSetup(game);return false;}
        if(CatalogDownload!=null){Error("Wait for the current installation to finish.",null);return false;}
        try{EnsureCodStopped(game);return true;}catch(Exception ex){Error("Close the game before importing mods.",ex);return false;}
    }
    string ImportDestination(CatalogGame game,string title) {
        bool map;
        using(var dialog=CatalogDialog("Import "+title,520,292)) {
            var options=new List<RadioButton>();var mod=CatalogChoice(dialog,"Mod","Install into the supported mods folder.",66,true,options);options.Add(mod);
            bool maps=!new[]{"ghosts","aw","mw2r"}.Contains(game.Id);
            var choice=CatalogChoice(dialog,"Custom map",maps?"Install into the supported usermaps folder.":"This client does not support a usermaps import folder.",142,maps,options);options.Add(choice);mod.Checked=true;
            CatalogDialogButtons(dialog,"Import");if(dialog.ShowDialog(this)!=DialogResult.OK)return null;map=choice.Checked;
        }
        string name=System.Text.RegularExpressions.Regex.Replace(title,@"[^A-Za-z0-9_-]","_").Trim('_');if(name.Length==0)name="imported_mod";if(name.Length>70)name=name.Substring(0,70);
        return (map?"usermaps/":"mods/")+name;
    }
    void ImportModFolder(CatalogGame game) {
        if(!CanImportMod(game))return;
        using(var picker=new FolderBrowserDialog{Description="Select the mod folder supplied by its author",ShowNewFolderButton=false}) {
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string source=picker.SelectedPath,title=Path.GetFileName(source.TrimEnd('\\'));string destination=ImportDestination(game,title);if(destination==null)return;
            RunLocalImport(game,source,title,destination);
        }
    }
    void RunLocalImport(CatalogGame game,string source,string title,string destination) {
        string id="import_"+destination.Replace('/','_');var roots=ModRoots(game);string rootName=roots.ContainsKey("storage")?"storage":"game",root=roots[rootName];
        string target=ModCatalogInstaller.At(root,destination);string sourceFull=Path.GetFullPath(source).TrimEnd('\\');
        if(target.Equals(sourceFull,StringComparison.OrdinalIgnoreCase) || target.StartsWith(sourceFull+"\\",StringComparison.OrdinalIgnoreCase) || sourceFull.StartsWith(target+"\\",StringComparison.OrdinalIgnoreCase)){Error("Choose a source outside the destination mod folder.",null);return;}
        if(RunModJob("Import "+title,(progress,cancel)=>Task.Run(()=>ModCatalogInstaller.RecordFiles(game.Id,id,title,CatalogFolder(game),root,rootName,source,destination,progress,cancel),cancel)))ShowPage();
    }
    void ImportModZip(CatalogGame game) {
        if(!CanImportMod(game))return;
        using(var picker=new OpenFileDialog{Title="Select the author's mod ZIP",Filter="ZIP archives|*.zip",CheckFileExists=true,RestoreDirectory=true}) {
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            string archive=picker.FileName,title=Path.GetFileNameWithoutExtension(archive),destination=ImportDestination(game,title);if(destination==null)return;
            string id="import_"+destination.Replace('/','_'),stage=ModCatalogInstaller.At(ModCatalogInstaller.DirectoryFor(game.Id,id),"import-stage/"+Guid.NewGuid().ToString("N"));
            var roots=ModRoots(game);string rootName=roots.ContainsKey("storage")?"storage":"game";
            bool success=RunModJob("Import "+title,(progress,cancel)=>Task.Run(()=> {
                using(var zip=System.IO.Compression.ZipFile.OpenRead(archive)) {
                    var entries=zip.Entries.Where(entry=>!entry.FullName.EndsWith("/",StringComparison.Ordinal)).ToArray();
                    if(entries.Length==0 || entries.Length>50000 || entries.Select(entry=>entry.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=entries.Length)throw new IOException("Invalid mod ZIP inventory.");
                    long total=entries.Sum(entry=>entry.Length);if(total>200L*1024*1024*1024)throw new IOException("Mod ZIP is too large.");
                    foreach(var entry in entries)ModCatalogInstaller.Relative(entry.FullName);
                    string prefix="";var first=entries[0].FullName.Split('/');if(first.Length>1 && entries.All(entry=>entry.FullName.StartsWith(first[0]+"/",StringComparison.Ordinal)))prefix=first[0]+"/";
                    int done=0;foreach(var entry in entries) {
                        cancel.ThrowIfCancellationRequested();string path=ModCatalogInstaller.At(stage,entry.FullName.Substring(prefix.Length));Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using(var input=entry.Open())using(var output=File.Create(path)){var bytes=new byte[131072];int count;while((count=input.Read(bytes,0,bytes.Length))>0){cancel.ThrowIfCancellationRequested();output.Write(bytes,0,count);}}
                        progress.Report(new ModCatalogInstaller.Status(.5*++done/entries.Length,"Extracting local mod ZIP"));
                    }
                }
                ModCatalogInstaller.RecordFiles(game.Id,id,title,CatalogFolder(game),roots[rootName],rootName,stage,destination,progress,cancel);
            },cancel));
            if(success)ShowPage();
        }
    }
    async Task InstallCatalogMod(CatalogGame game,string id,IProgress<ModCatalogInstaller.Status> progress,CancellationToken cancel,HashSet<string> dependencies) {
        if(!dependencies.Add(id))return;
        if(dependencies.Count>100)throw new IOException("This Workshop dependency list is too large.");
        string json=await FetchModCatalog("/v1/item?archives=1&game="+game.Id+"&id="+Uri.EscapeDataString(id));
        var data=new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(json) as Dictionary<string,object>;object wrapped;
        if(data==null)throw new IOException("Mod details are missing.");
        if(data.TryGetValue("item",out wrapped))data=wrapped as Dictionary<string,object>;
        if(data==null || ServerText(data,"id")!=id)throw new IOException("Unexpected mod identity.");
        if(ModFlag(data,"comingSoon"))throw new IOException("This mod is coming soon and cannot be installed yet.");
        object children;if(data.TryGetValue("children",out children))foreach(var child in (children as object[]??new object[0]).OfType<Dictionary<string,object>>()) {
            string childId=ServerText(child,"id");if(childId.Length>0)await InstallCatalogMod(game,childId,progress,cancel,dependencies);
        }
        if(game.Id=="bo3") {
            await SteamWorkshopInstaller.Install(id,ServerText(data,"title"),ServerText(data,"kind"),CatalogFolder(game),progress,cancel);
            object updated;if(data.TryGetValue("updatedAt",out updated))ModCatalogInstaller.SetRemoteVersion(game.Id,id,CatalogFolder(game),Convert.ToString(updated,System.Globalization.CultureInfo.InvariantCulture));
        }else {
            var plan=ModCatalogInstaller.Parse(game.Id,id,json);
            await ModCatalogInstaller.Install(plan,CatalogFolder(game),ModRoots(game),BlackOpsIIInstaller.ModProtectedPaths(game.Id,game.Clients),progress,cancel);
        }
    }
    void ShowModDetails(CatalogGame game,string id,Dictionary<string,object> data) {
        string title=ServerText(data,"title"),version=ServerText(data,"version");bool coming=ModFlag(data,"comingSoon");
        var record=ModCatalogInstaller.Read(game.Id,id,CatalogFolder(game));
        bool install=false,remove=false;
        using(var dialog=CatalogDialog(title,620,475)) {
            var about=Copy("by "+ServerText(data,"author")+(version.Length>0?"  ·  "+version:""),9,Muted);about.Location=new Point(24,68);dialog.Controls.Add(about);
            var description=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=ServerText(data,"description"),
                BackColor=TileColor,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Location=new Point(24,100),Size=new Size(572,238)};
            dialog.Controls.Add(description);
            string state=coming?"Coming soon · no installable files are available.":record!=null && record.complete?"Installed · choose Update / repair to check the latest files.":"Not installed";
            if(ModFlag(data,"changesGameFiles"))state+=" · This mod changes game files; originals are backed up.";
            var note=Copy(state,9,coming?Muted:Ink);note.AutoSize=false;note.SetBounds(24,350,572,48);dialog.Controls.Add(note);
            var next=CatalogDialogButtons(dialog,record==null?"Install":"Update / repair");next.Enabled=!Offline && !coming;
            if(game.Id=="bo3") {
                var steam=Action("Steam Workshop",delegate{OpenTarget("https://steamcommunity.com/sharedfiles/filedetails/?id="+id);});steam.AutoSize=false;steam.SetBounds(24,415,142,38);dialog.Controls.Add(steam);
            }
            if(record!=null) {
                var uninstall=Action("Uninstall",delegate{remove=true;dialog.DialogResult=DialogResult.Yes;});uninstall.AutoSize=false;uninstall.SetBounds(game.Id=="bo3"?174:24,415,104,38);dialog.Controls.Add(uninstall);
            }
            install=dialog.ShowDialog(this)==DialogResult.OK;
        }
        if(!install && !remove)return;
        if(!CatalogReady(game)){ShowCatalogSetup(game);return;}
        if(CatalogDownload!=null){Error("Wait for the current installation to finish.",null);return;}
        try{EnsureCodStopped(game);}catch(Exception ex){Error("Close the game before changing its mods.",ex);return;}
        if(install && ModFlag(data,"changesGameFiles") && MessageBox.Show(this,"This mod changes game files. PERSEUS backs up replaced originals. Continue?",title,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        bool success=RunModJob(title,(progress,cancel)=>remove
            ?Task.Run(()=>ModCatalogInstaller.Uninstall(record,ModRoots(game),cancel),cancel)
            :InstallCatalogMod(game,id,progress,cancel,new HashSet<string>(StringComparer.Ordinal)));
        if(success){WriteLog((remove?"Mod removed: ":"Mod installed: ")+game.Id+"/"+id);ShowPage();}
    }
    bool RunModJob(string title,Func<IProgress<ModCatalogInstaller.Status>,CancellationToken,Task> operation) {
        bool success=false,running=false,wantsClose=false,pauseRequested=false;CancellationTokenSource active=null;TaskCompletionSource<bool> resume=null;
        using(var dialog=CatalogDialog(title,520,250)) {
            var status=Copy("Preparing mod install",10,Ink);status.AutoSize=false;status.SetBounds(24,72,472,66);
            var meter=new ProgressBar{Location=new Point(24,147),Size=new Size(472,22),Style=ProgressBarStyle.Marquee};
            var pause=Action("Pause",delegate{if(active!=null){pauseRequested=true;active.Cancel();}});
            var retry=Action("Resume",delegate{if(resume!=null)resume.TrySetResult(true);});retry.Enabled=false;
            var close=Action("Cancel",delegate{wantsClose=true;if(active!=null)active.Cancel();if(resume!=null)resume.TrySetResult(false);if(!running)dialog.Close();});
            pause.AutoSize=retry.AutoSize=close.AutoSize=false;pause.SetBounds(172,194,100,38);retry.SetBounds(280,194,100,38);close.SetBounds(388,194,108,38);
            dialog.Controls.AddRange(new Control[]{status,meter,pause,retry,close});
            var progress=new Progress<ModCatalogInstaller.Status>(value=>{if(dialog.IsDisposed)return;status.Text=value.Message;meter.Style=value.Fraction.HasValue?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;if(value.Fraction.HasValue)meter.Value=Math.Max(0,Math.Min(100,(int)(value.Fraction.Value*100)));});
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){wantsClose=true;if(resume!=null)resume.TrySetResult(false);if(running){e.Cancel=true;if(active!=null)active.Cancel();}};
            dialog.Shown+=async delegate {
                while(!wantsClose) {
                    running=true;pauseRequested=false;pause.Enabled=true;retry.Enabled=false;
                    using(active=new CancellationTokenSource()) {
                        CatalogDownload=active;
                        try {await operation(progress,active.Token);success=true;status.Text="Completed and verified";meter.Style=ProgressBarStyle.Continuous;meter.Value=100;break;}
                        catch(OperationCanceledException){if(wantsClose)break;status.Text=pauseRequested?"Paused · downloaded files are retained":"Canceled";}
                        catch(Exception ex){status.Text=ex.Message;WriteLog("Mod operation failed: "+ex.Message);}
                        finally{CatalogDownload=null;active=null;running=false;}
                    }
                    pause.Enabled=false;retry.Enabled=true;retry.Text=pauseRequested?"Resume":"Retry";
                    resume=new TaskCompletionSource<bool>();await resume.Task;resume=null;
                }
                running=false;pause.Enabled=retry.Enabled=false;
                if(wantsClose)dialog.Close();else close.Text="Close";
            };
            dialog.ShowDialog(this);return success;
        }
    }
}
