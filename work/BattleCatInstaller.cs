using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class BattleCatInstaller {
    internal const string MalsServer = "https://195.26.247.55";
    internal const string BattleCatServer = "https://77.90.57.225";
    internal const string PackageUrl = "https://github.com/BattleCat-Team/BattleCat-Assets/releases/download/base_release/BattleCat-Client.zip";
    internal const string PackageHash = "6BDCAA5530929F41A57ECD9E80DB9D09CD801938C60182E3C4352AE3DEF38B9C";
    internal const long PackageSize = 10855347, InstalledSize = 20444937;
    internal static readonly string[] Files = {"battlecat/host.zip","battlecat/licenses/THIRD_PARTY.txt","BattleCatLauncher.exe",
        "BattlEye/BELauncher.ini","inject/BattleCat.dll","upc_r2_loader64.dll","uplay_r264.dll"};
    internal static void RefreshExistingServers() {
        string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat");
        if(!File.Exists(Path.Combine(directory,"settings.json")))return;
        // A running BattleCat owns its settings. Play retries migration after it closes.
        try {ConfigureServer(directory,null);}catch(IOException) {}catch(UnauthorizedAccessException) {}
    }
    internal static void ConfigureServer(string directory,string playerName) {
        string liveSettings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat");
        if (String.Equals(Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar),Path.GetFullPath(liveSettings),StringComparison.OrdinalIgnoreCase)) {
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("BattleCatLauncher")) using (process)
                throw new IOException("Close BattleCat before configuring its server list.");
            foreach (var process in System.Diagnostics.Process.GetProcessesByName("battlecat-launcher")) using (process)
                throw new IOException("Close BattleCat before configuring its server list.");
        }
        SafeDirectory(directory);
        string path = Target(directory,"settings.json");
        var json = new JavaScriptSerializer();
        bool existing = File.Exists(path);
        Dictionary<string,object> data;
        if (existing) {
            try { data = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path)); }
            catch (ArgumentException) { throw new InvalidDataException("BattleCat settings are unreadable; existing settings were preserved."); }
            if (data == null || !data.ContainsKey("servers") || !(data["servers"] is System.Collections.IList))
                throw new InvalidDataException("BattleCat settings have an unsupported format; existing settings were preserved.");
        } else data = new Dictionary<string,object> {
            {"servers",new object[0]},{"selected",BattleCatServer},
            {"playerName",String.IsNullOrWhiteSpace(playerName) ? "XDefiantPlayer" : playerName},
            {"multipleInstances",false},{"allowHosting",false},{"inputFix",true}
        };
        var servers = new List<object>(((System.Collections.IEnumerable)data["servers"]).Cast<object>());
        bool changed = false;
        // Retire only the known previous official endpoint. Never move its
        // server identity to the replacement address: trust belongs to a host.
        Func<string,bool> retired = value => {
            Uri uri;
            return Uri.TryCreate(value ?? "",UriKind.Absolute,out uri) &&
                (uri.Scheme=="https" || uri.Scheme=="http") && (uri.Host=="45.94.31.65" || uri.Host=="108.175.1.244" || uri.Host=="185.246.152.87") && uri.IsDefaultPort &&
                (uri.AbsolutePath=="/" || uri.AbsolutePath=="") && uri.Query.Length==0 && uri.Fragment.Length==0;
        };
        int removed=servers.RemoveAll(item => {
            var server=item as Dictionary<string,object>; object address;
            return server!=null && server.TryGetValue("address",out address) && retired(address as string);
        });
        if(removed>0) changed=true;
        object previousSelection;
        if(data.TryGetValue("selected",out previousSelection) && retired(previousSelection as string)) {
            data["selected"]=BattleCatServer; changed=true;
        }
        foreach (string address in new [] {BattleCatServer,MalsServer}) {
            string name = address == MalsServer ? "Mals NA Central Server" : "BattleCat Official";
            var found = servers.OfType<Dictionary<string,object>>().FirstOrDefault(server => server.ContainsKey("address") &&
                String.Equals((server["address"] as string ?? "").TrimEnd('/'),address,StringComparison.OrdinalIgnoreCase));
            if (found == null) {
                servers.Add(new Dictionary<string,object> { {"name",name},{"address",address},{"preferP2p",false} });
                changed = true;
            } else if (address == MalsServer && (!found.ContainsKey("name") || (found["name"] as string) != name)) {
                found["name"] = name; changed = true;
            }
        }
        if (existing && !changed) return;
        data["servers"] = servers;
        if (!existing || !data.ContainsKey("selected") || String.IsNullOrWhiteSpace(data["selected"] as string)) data["selected"] = BattleCatServer;
        Directory.CreateDirectory(directory);
        string temporary = Target(directory,"settings.perseus-" + Guid.NewGuid().ToString("N") + ".tmp");
        try {
            File.WriteAllText(temporary,json.Serialize(data));
            if (existing) File.Replace(temporary,path,Target(directory,"settings.before-perseus-" + Guid.NewGuid().ToString("N") + ".json"));
            else File.Move(temporary,path);
        } finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static void ValidateGame(string folder) {
        if (!File.Exists(Path.Combine(folder,"XDefiant.exe"))) throw new IOException("Select the existing game folder containing XDefiant.exe.");
        string version = Path.Combine(folder,"version.txt");
        if (!File.Exists(version) || new FileInfo(version).Length > 4096) throw new IOException("XDefiant version.txt is missing or invalid. Season 3 main_1963 is required.");
        string text = File.ReadAllText(version);
        if (!text.StartsWith("main_",StringComparison.Ordinal) ||
            (text.IndexOf("_1963_",StringComparison.Ordinal) < 0 && text.Trim() != "main_1963"))
            throw new IOException("This XDefiant build is unsupported. BattleCat requires Season 3 main_1963.");
    }
    internal static bool Ready(string folder) {
        try { ValidateGame(folder); return Files.All(file => File.Exists(Path.Combine(folder,file.Replace('/',Path.DirectorySeparatorChar)))); }
        catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    static void SafeDirectory(string folder) {
        for (var current = new DirectoryInfo(Path.GetFullPath(folder)); current != null; current = current.Parent)
            if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("BattleCat installation cannot write through linked folders.");
    }
    static string Target(string root,string relative) {
        string path = Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid BattleCat package path.");
        SafeDirectory(Path.GetDirectoryName(path));
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("BattleCat installation cannot replace a linked file.");
        return path;
    }
    internal static void ValidatePackage(string zip) {
        using (var archive = ZipFile.OpenRead(zip)) {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var entry in archive.Entries) {
                if (!Files.Contains(entry.FullName,StringComparer.Ordinal) || !seen.Add(entry.FullName) || entry.Length <= 0 || entry.Length > InstalledSize)
                    throw new InvalidDataException("The BattleCat package has an unexpected, duplicate or oversized file.");
                total += entry.Length;
            }
            if (seen.Count != Files.Length || total != InstalledSize) throw new InvalidDataException("The BattleCat package is incomplete.");
        }
    }
    internal static void VerifyPackage(string zip) {
        using (var input = File.OpenRead(zip)) using (var hash = SHA256.Create())
            if (input.Length != PackageSize || BitConverter.ToString(hash.ComputeHash(input)).Replace("-","") != PackageHash)
                throw new InvalidDataException("BattleCat package verification failed. Retry the download. If Windows blocked it, review the detection; PERSEUS will not bypass it.");
        ValidatePackage(zip);
    }
    static void CheckRunning(string root) {
        foreach (string name in new[] {"XDefiant","BattleCatLauncher","battlecat-launcher"})
            foreach (var process in System.Diagnostics.Process.GetProcessesByName(name)) using (process) {
                try {
                    if (String.Equals(Path.GetDirectoryName(process.MainModule.FileName),Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Close XDefiant and BattleCat before installing their client files.");
                } catch (InvalidOperationException) {}
                catch (System.ComponentModel.Win32Exception) { throw new IOException("Close XDefiant and BattleCat before installing their client files."); }
            }
    }
    internal static void InstallPackage(string root,string zip,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        root = Path.GetFullPath(root);
        SafeDirectory(root); ValidateGame(root); CheckRunning(root); VerifyPackage(zip);
        token.ThrowIfCancellationRequested();
        string work = Target(root,".perseus-battlecat/" + Guid.NewGuid().ToString("N"));
        string stage = Path.Combine(work,"staged"), backup = Path.Combine(work,"backup");
        Directory.CreateDirectory(stage);
        var changed = new List<string>(); bool complete = false;
        try {
            using (var archive = ZipFile.OpenRead(zip)) foreach (var entry in archive.Entries) {
                token.ThrowIfCancellationRequested();
                string destination = Target(stage,entry.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)); entry.ExtractToFile(destination);
            }
            foreach (string file in Files) {
                token.ThrowIfCancellationRequested(); string destination = Target(root,file);
                if (File.Exists(destination)) {
                    using (var probe = new FileStream(destination,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {}
                    string saved = Target(backup,file);
                    Directory.CreateDirectory(Path.GetDirectoryName(saved)); File.Copy(destination,saved);
                }
            }
            CheckRunning(root); long installed = 0;
            foreach (string file in Files) {
                token.ThrowIfCancellationRequested(); string destination = Target(root,file);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)); changed.Add(file);
                string staged = Target(stage,file); long size = new FileInfo(staged).Length;
                if (File.Exists(destination)) File.Replace(staged,destination,null); else File.Move(staged,destination);
                installed += size;
                if (progress != null) progress.Report(new BlackOpsIIInstaller.InstallProgress(PackageSize+installed,PackageSize+InstalledSize,PackageSize,changed.Count,Files.Length,file));
            }
            complete = true;
        } catch {
            // Do not clean the journal if rollback itself fails: retain original files for recovery.
            foreach (string file in Enumerable.Reverse(changed)) {
                string destination = Target(root,file), saved = Target(backup,file);
                if (File.Exists(saved)) File.Copy(saved,destination,true); else if (File.Exists(destination)) File.Delete(destination);
            }
            throw;
        } finally {
            if (Directory.Exists(stage)) Directory.Delete(stage,true);
            // Backups are deliberately retained after success and failure.
            if (complete && progress != null) progress.Report(new BlackOpsIIInstaller.InstallProgress(PackageSize+InstalledSize,PackageSize+InstalledSize,PackageSize,Files.Length,Files.Length,"BattleCat client ready"));
        }
    }
    internal static async Task Install(string root,IProgress<BlackOpsIIInstaller.InstallProgress> progress,CancellationToken token) {
        ValidateGame(root); SafeDirectory(root); CheckRunning(root);
        using (var installLock = new FileStream(Target(root,".perseus-battlecat-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
        string zip = Path.Combine(Path.GetTempPath(),"perseus-battlecat-" + Guid.NewGuid().ToString("N") + ".zip");
        try {
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            using (var response = await http.GetAsync(PackageUrl,HttpCompletionOption.ResponseHeadersRead,token)) {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value != PackageSize)
                    throw new InvalidDataException("The BattleCat package changed. A verified PERSEUS client-package update is needed.");
                using (var source = await response.Content.ReadAsStreamAsync())
                using (var output = new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)) {
                    byte[] buffer = new byte[81920]; long total = 0; int count;
                    while ((count = await source.ReadAsync(buffer,0,buffer.Length,token)) != 0) {
                        total += count; if (total > PackageSize) throw new InvalidDataException("BattleCat download exceeded the verified package size.");
                        await output.WriteAsync(buffer,0,count,token);
                        if (progress != null) progress.Report(new BlackOpsIIInstaller.InstallProgress(total,PackageSize+InstalledSize,total,0,Files.Length,"BattleCat-Client.zip"));
                    }
                }
            }
            await Task.Run(() => InstallPackage(root,zip,progress,token),token);
        } finally { if (File.Exists(zip)) File.Delete(zip); }
        }
    }
}
