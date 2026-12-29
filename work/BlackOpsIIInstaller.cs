using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class BlackOpsIIInstaller {
    const int TransferCount = 4;
    const long RangeChunkSize = 8 * 1024 * 1024;
    internal const string ProjectBO4Revision = "01c9a64a1698d1b20557a5338654d613e840c49c";
    const string WorldWarIIFallback = "https://github.com/NEXARYSE/PERSEUS/releases/download/wwii-mp-file-d99af4b9/common_mp.ff";
    const string WorldWarIIFallbackSha256 = "7F1053AAB40CA5E2FF31715D2F86B0B4BD6D9E37BB99D2D5D9DF8CCC56B2B869";
    static readonly TimeSpan TransferIdleTimeout = TimeSpan.FromSeconds(90);
    internal sealed class InstallProgress {
        public readonly long ReadyBytes, TotalBytes, NetworkBytes;
        public readonly int ReadyFiles, TotalFiles;
        public readonly string Path;
        public readonly double? Fraction;

        public InstallProgress(long readyBytes,long totalBytes,long networkBytes,int readyFiles,int totalFiles,string path,double? fraction = null) {
            ReadyBytes = readyBytes;
            TotalBytes = totalBytes;
            NetworkBytes = networkBytes;
            ReadyFiles = readyFiles;
            TotalFiles = totalFiles;
            Path = path;
            Fraction = fraction;
        }
    }
    static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
        Timeout = TimeSpan.FromMinutes(2)
    };
    static readonly string[] GameMirrors = {
        "https://cdn-na.cbservers.dev/",
        "https://cdn-eu.cbservers.dev/",
        "https://cdn-na.cbservers.xyz/",
        "https://cdn-weu.cbservers.xyz/"
    };
    static readonly string[] WorldWarIIMirrors = {
        "https://cdn-na.cbservers.dev/",
        "https://cdn-eu.cbservers.dev/",
        "https://cdn-na.cbservers.xyz/",
        "https://cdn-weu.cbservers.xyz/"
    };
    static readonly string[] ClientMirrors = {
        "https://cdn-na.cbservers.dev/updater/",
        "https://cdn-eu.cbservers.dev/updater/",
        "https://media.githubusercontent.com/media/CBServers/updater/main/updater/",
        "https://raw.githubusercontent.com/CBServers/updater/main/updater/"
    };
    static readonly string[] HashDependencies = {
        "System.Buffers", "System.IO.Hashing", "System.Memory",
        "System.Numerics.Vectors", "System.Runtime.CompilerServices.Unsafe"
    };

    sealed class Entry {
        public string Path, Hash, Component, Source, Destination, Revision;
        public long Size;
        public bool ClientFile;
    }

    internal sealed class InstallComponent {
        public string Id, Label;
        public bool Required, Visible, DefaultEnabled;
        public long Size;
    }

    static Dictionary<string,object> GameManifest(string game) {
        return (Dictionary<string,object>)ReadManifest(game == "bo2" ? "BlackOpsII.Game.json" : game + ".game.json");
    }

    public static InstallComponent[] GetComponents(string game) {
        if (game == "hmw") {
            var files = ReadEntries(game,new string[0]).ToArray();
            return new[] {
                new InstallComponent { Id = "base", Label = "Base Game (Modern Warfare Remastered)",
                    Required = true, Visible = true, DefaultEnabled = true,
                    Size = files.Where(file => file.Component == "base").Sum(file => file.Size) },
                new InstallComponent { Id = "hmw", Label = "HMW Files",
                    Required = true, Visible = true, DefaultEnabled = true,
                    Size = files.Where(file => file.Component == "hmw").Sum(file => file.Size) }
            };
        }
        var values = (Dictionary<string,object>)GameManifest(game)["components"];
        return values.Select(entry => {
            var fields = (Dictionary<string,object>)entry.Value;
            return new InstallComponent {
                Id = entry.Key, Label = (string)fields["displayName"], Required = (bool)fields["required"],
                Visible = (bool)fields["show"], DefaultEnabled = (bool)fields["defaultEnabled"],
                Size = Convert.ToInt64(fields["totalSize"],CultureInfo.InvariantCulture)
            };
        }).OrderBy(component => component.Id == "base" ? 0 :
            component.Id == "sp" ? 1 : component.Id == "mp" ? 2 : component.Id == "zm" ? 3 : component.Id == "zc" ? 4 : 5).ToArray();
    }

    public static void EnableEmbeddedHasher() {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs args) {
            string name = new AssemblyName(args.Name).Name;
            if (!HashDependencies.Contains(name)) return null;
            using (var resource = typeof(BlackOpsIIInstaller).Assembly.GetManifestResourceStream(name + ".dll"))
            using (var memory = new MemoryStream()) {
                resource.CopyTo(memory);
                return Assembly.Load(memory.ToArray());
            }
        };
    }

    static object ReadManifest(string resource) {
        using (var stream = LauncherContent.Open(resource))
        using (var reader = new StreamReader(stream))
            return new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
    }

    static IEnumerable<Entry> ReadEntries(string game,string[] clients) {
        return ReadClientEntries(game,clients,null,null);
    }

    static IEnumerable<Entry> ReadClientEntries(string game,string[] clients,Dictionary<string,object> manifests,string revision) {
        var data = GameManifest(game);
        if (game == "hmw") {
            // Horizon shares MWR's base files but supplies its own executable and assets.
            // Keep overlapping HMW assets authoritative, including raw/video/default.bik.
            var overrides = new HashSet<string>(((object[])data["files"]).Cast<object[]>()
                .Select(row => (string)row[0]),StringComparer.OrdinalIgnoreCase);
            var components = new HashSet<string>(GetComponents("mwr")
                .Where(component => component.Required || component.DefaultEnabled).Select(component => component.Id));
            foreach (var file in ReadEntries("mwr",new string[0])) {
                if (!components.Contains(file.Component) || overrides.Contains(file.Path)) continue;
                file.Component = "base";
                yield return file;
            }
        }
        foreach (object[] row in (object[])data["files"]) {
            var file = ParseEntry(row,game == "hmw" ? "hmw" : (string)row[3],false);
            file.Source = game == "hmw" ? "h2m/" : game + "_game_files/";
            file.Destination = file.Path;
            yield return file;
        }
        foreach (string client in clients) {
            var resource = client == "t6" ? "BlackOpsII.Client.json" : client + ".client.json";
            foreach (var entry in ((object[])(manifests != null && manifests.ContainsKey(client) ? manifests[client] : ReadManifest(resource))).OfType<object[]>()) {
                if (client == "alt-launchers" && (string)entry[0] != "plutonium.exe" &&
                    !(game == "mw3" && (string)entry[0] == "alterware-launcher.exe")) continue;
                var file = ParseEntry(entry,"client",true);
                file.Revision = revision;
                file.Source = client == "iw7-mod" || client == "h1-mod" ? client + "/data/" : client + "/";
                bool appData = (entry.Length > 3 && Equals(entry[3],"appdata")) ||
                    ((client == "boiii" || client == "s2x") && file.Path.StartsWith("data/",StringComparison.Ordinal)) ||
                    ((client == "h1-mod" || client == "h2-mod") && file.Path.StartsWith("cdata/",StringComparison.Ordinal)) ||
                    (client == "iw7-mod" && !file.Path.Equals("iw7-mod.exe",StringComparison.OrdinalIgnoreCase));
                file.Destination = appData
                    ? ".perseus-clients/" + client + "/" + file.Path : file.Path;
                yield return file;
            }
        }
    }
    static Entry ParseEntry(object[] row,string component,bool clientFile) {
        string path = (string)row[0], hash = (string)row[2];
        long size = Convert.ToInt64(row[1],CultureInfo.InvariantCulture);
        if (size < 0 || !Regex.IsMatch(hash,clientFile ? "^[0-9A-F]{40}$" : "^[0-9A-F]{16}$") ||
            path.Split('/').Any(part => part.Length == 0 || part == "." || part == ".." ||
                part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid file in the Black Ops II manifest.");
        return new Entry { Path = path, Size = size, Hash = hash, Component = component, ClientFile = clientFile };
    }

    public static bool IsInstalled(string root,string component) {
        return File.Exists(Path.Combine(root,".perseus-" + component));
    }

    public static long GetSize(string game,string[] clients,string[] components) {
        return SelectedFiles(game,clients,components).Sum(file => file.Size);
    }

    static IEnumerable<Entry> SelectedFiles(string game,string[] clients,string[] components) {
        var selected = new HashSet<string>(components);
        selected.UnionWith(GetComponents(game).Where(component => component.Required ||
            (!component.Visible && component.DefaultEnabled)).Select(component => component.Id));
        return ReadEntries(game,clients).Where(file => file.ClientFile || selected.Contains(file.Component))
            .GroupBy(file => file.Destination,StringComparer.OrdinalIgnoreCase).Select(group => group.Last());
    }

    public static Task Install(string root,string game,string[] clients,string[] components,IProgress<InstallProgress> progress,CancellationToken token,bool clientsOnly = false) {
        return Task.Run(async () => {
            var files = SelectedFiles(game,clients,components).Where(file => !clientsOnly || file.ClientFile).ToArray();
            if (game == "ww2" && !clientsOnly) {
                var multiplayer = files.FirstOrDefault(file => !file.ClientFile && file.Path == "common_mp.ff");
                if (multiplayer != null && !Matches(Path.Combine(root,multiplayer.Destination),multiplayer,token))
                    await CheckWorldWarIIMultiplayerSource(multiplayer,token).ConfigureAwait(false);
            }
            await InstallFiles(root,files,progress,token,clientsOnly).ConfigureAwait(false);
            if (game == "hmw") ApplyHorizonClientSettings(root);
        },token);
    }

    internal static async Task<Dictionary<string,object>> CurrentClientManifests(string[] clients,CancellationToken token,Action<string> revisionReady) {
        string revision;
        using (var request = new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/CBServers/updater/commits/main")) {
            request.Headers.UserAgent.ParseAdd("PERSEUS/1.0");
            using (var response = await Client.SendAsync(request,token).ConfigureAwait(false)) {
                response.EnsureSuccessStatusCode();
                var data = (Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                revision = (string)data["sha"];
                if (!Regex.IsMatch(revision,"^[a-f0-9]{40}$")) throw new InvalidDataException("Invalid client update revision.");
            }
        }
        var result = new Dictionary<string,object>();
        foreach (string client in clients) {
            string manifest = client == "iw7-mod" || client == "h1-mod" ? client + "/files.json" : client + ".json";
            using (var response = await Client.GetAsync("https://raw.githubusercontent.com/CBServers/updater/" + revision + "/updater/" + manifest,token).ConfigureAwait(false)) {
                response.EnsureSuccessStatusCode();
                var rows = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(await response.Content.ReadAsStringAsync().ConfigureAwait(false)) as object[];
                if (rows == null || !rows.OfType<object[]>().Any()) throw new InvalidDataException("Empty client manifest: " + client);
                foreach (var row in rows.OfType<object[]>()) ParseEntry(row,"client",true);
                result.Add(client,rows);
            }
        }
        revisionReady(revision);
        return result;
    }

    internal static async Task VerifyCurrentClients(string root,string game,string[] clients,IProgress<InstallProgress> progress,CancellationToken token) {
        if (game == "hmw") {
            // Horizon has no upstream client-manifest feed. Verify its executable against
            // the bundled release manifest, without hashing its 28 GB of map assets.
            var executable = ReadEntries(game,new string[0]).Where(file => file.Path == "hmw-mod.exe").ToArray();
            string target = SafePath(root,"hmw-mod.exe");
            if (File.Exists(target) && HorizonClientHash(File.ReadAllBytes(target)) == "6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A") return;
            await InstallFiles(root,executable,progress,token,true).ConfigureAwait(false);
            ApplyHorizonClientSettings(root);
            return;
        }
        if (progress != null) progress.Report(new InstallProgress(0,0,0,0,0,"Checking for client updates",0));
        string revision = null;
        var manifests = await CurrentClientManifests(clients,token,value => revision = value).ConfigureAwait(false);
        var files = ReadClientEntries(game,clients,manifests,revision).Where(file => file.ClientFile)
            .GroupBy(file => file.Destination,StringComparer.OrdinalIgnoreCase).Select(group => group.Last()).ToArray();
        await InstallFiles(root,files,progress,token,true).ConfigureAwait(false);
        if (game == "ww2") {
            string target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"s2x");
            foreach (var file in files.Where(entry => entry.Path.StartsWith("data/",StringComparison.Ordinal))) {
                string source = SafePath(root,file.Destination), destination = SafePath(target,file.Path);
                if (!Matches(source,file)) throw new InvalidDataException("The current S2x package failed verification: " + file.Path);
                if (Matches(destination,file)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                if (File.Exists(destination)) {
                    string backup = SafePath(target,".perseus-original/" + Guid.NewGuid().ToString("N") + "/" + file.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    File.Copy(destination,backup,true);
                }
                File.Copy(source,destination,true);
            }
        }
    }

    internal static void ApplyHorizonClientSettings(string root) {
        RestoreHorizonClientSettings(root);
        const string originalHash = "940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8";
        const string replacementHash = "6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A";
        const int offset = 11382996, capacity = 1603;
        using (var gate = new Mutex(false,"Local\\PERSEUS-HMW-UnlockPolicy")) {
            bool locked = false;
            try {
                try { locked = gate.WaitOne(TimeSpan.FromSeconds(10)); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("HorizonMW is already being prepared. Try again shortly.");
                string target = SafePath(root,"hmw-mod.exe");
                foreach (var process in System.Diagnostics.Process.GetProcessesByName("hmw-mod")) {
                    using (process) {
                        try {
                            if (String.Equals(process.MainModule.FileName,Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase))
                                throw new IOException("Close HorizonMW before applying its client settings.");
                        } catch (InvalidOperationException) { /* Exited during inspection. */ }
                        catch (System.ComponentModel.Win32Exception) {
                            throw new IOException("Close HorizonMW before applying its client settings.");
                        }
                    }
                }
                byte[] bytes = File.ReadAllBytes(target);
                string hash = HorizonClientHash(bytes);
                if (hash == replacementHash) return;
                if (hash != originalHash)
                    throw new IOException("This HorizonMW client version is not supported by the Unlock All policy. Verify the installation through PERSEUS.");
                string script;
                using (var stream = LauncherContent.Open("hmw-no-unlockall.lua"))
                using (var reader = new StreamReader(stream)) script = reader.ReadToEnd().Replace("\r\n","\n").TrimEnd('\r','\n') + "\n";
                byte[] replacement = System.Text.Encoding.ASCII.GetBytes(script);
                if (replacement.Length > capacity || bytes.Length < offset + capacity)
                    throw new IOException("Invalid HorizonMW policy resource.");
                string backup = SafePath(root,"hmw-mod.exe.perseus-unlocks-original");
                if (File.Exists(backup) && HorizonClientHash(File.ReadAllBytes(backup)) != originalHash)
                    throw new IOException("The HorizonMW original-client backup does not match this version.");
                if (!File.Exists(backup)) File.Copy(target,backup);
                for (int index = 0; index < capacity; index++) bytes[offset + index] = 32;
                Array.Copy(replacement,0,bytes,offset,replacement.Length);
                if (HorizonClientHash(bytes) != replacementHash)
                    throw new IOException("HorizonMW policy verification failed; the client was not replaced.");
                string temporary = SafePath(root,"hmw-mod.exe.perseus-policy.part");
                try {
                    File.WriteAllBytes(temporary,bytes);
                    if (HorizonClientHash(File.ReadAllBytes(target)) != originalHash)
                        throw new IOException("HorizonMW changed while its settings were being applied. Try again.");
                    File.Replace(temporary,target,null);
                } finally { if (File.Exists(temporary)) File.Delete(temporary); }
            } finally { if (locked) gate.ReleaseMutex(); }
        }
    }

    // Undo only PERSEUS's recognized HMW policies. Stock and unrelated clients
    // stay untouched; never treat a modified client as an original backup.
    internal static void RestoreHorizonClientSettings(string root) {
        const string originalHash = "940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8";
        const string previousHash = "C38409F82F073437CDA4EE4210B717DF8335154F829E07AFDF0C14E90F9B42D9";
        const string previousStatsHash = "5F76FA17C69E3112151123FE2816F69D7536D738F44ECE0E5D3955AB9F3D20E3";
        const string lockedStatsHash = "6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A";
        using (var gate = new Mutex(false,"Local\\PERSEUS-HMW-UnlockPolicy")) {
            bool locked = false;
            try {
                try { locked = gate.WaitOne(TimeSpan.FromSeconds(10)); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("HorizonMW is already being prepared. Try again shortly.");
                string target = SafePath(root,"hmw-mod.exe");
                string hash = HorizonClientHash(File.ReadAllBytes(target));
                if (hash != previousHash && hash != previousStatsHash && hash != lockedStatsHash) return;
                foreach (var process in System.Diagnostics.Process.GetProcessesByName("hmw-mod")) {
                    using (process) {
                        try {
                            if (String.Equals(process.MainModule.FileName,Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase))
                                throw new IOException("Close HorizonMW before applying its client settings.");
                        } catch (InvalidOperationException) { /* Process exited during inspection. */ }
                        catch (System.ComponentModel.Win32Exception) {
                            throw new IOException("Close HorizonMW before applying its client settings.");
                        }
                    }
                }
                string backup = SafePath(root,"hmw-mod.exe.perseus-unlocks-original");
                if (!File.Exists(backup))
                    throw new IOException("The original HorizonMW backup is missing. Verify the installation through PERSEUS to restore Unlock All and Stats.");
                byte[] bytes = File.ReadAllBytes(backup);
                if (HorizonClientHash(bytes) != originalHash)
                    throw new IOException("The HorizonMW original-client backup is invalid. Verify the installation through PERSEUS to restore Unlock All and Stats.");
                string temporary = SafePath(root,"hmw-mod.exe.perseus-policy.part");
                try {
                    File.WriteAllBytes(temporary,bytes);
                    if (HorizonClientHash(File.ReadAllBytes(temporary)) != originalHash)
                        throw new IOException("HorizonMW restoration verification failed; the client was not replaced.");
                    if (HorizonClientHash(File.ReadAllBytes(target)) != hash)
                        throw new IOException("HorizonMW changed while its settings were being applied. Try again.");
                    File.Replace(temporary,target,null);
                } finally { if (File.Exists(temporary)) File.Delete(temporary); }
            } finally { if (locked) gate.ReleaseMutex(); }
        }
    }

    static string HorizonClientHash(byte[] bytes) {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }

    internal static void ApplyWorldWarIIClientSettings(string clientRoot) {
        WriteWorldWarIIClientScript(clientRoot,"ww2-unlocks.lua","data/ui_scripts/mp/patches/unlocks.lua");
        WriteWorldWarIIClientScript(clientRoot,"ww2-nexaverse-servers.lua","data/ui_scripts/mp/perseus_servers/__init__.lua");
    }

    // S2x currency 2 is local COD Points. Never change a wallet while S2x is running.
    internal static void GrantWorldWarIIPoints(string clientRoot) {
        using (var gate = new Mutex(false,"Local\\PERSEUS-WWII-WelcomePoints")) {
            bool locked = false;
            try {
                try { locked = gate.WaitOne(TimeSpan.FromSeconds(5)); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("Another PERSEUS window is updating the WWII wallet.");
                if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0)
                    throw new IOException("Close WWII before updating its wallet.");
                string profiles = Path.Combine(clientRoot,"profiles");
                EnsureSafeDirectory(profiles);
                if (Directory.GetDirectories(profiles).Length == 0)
                    EnsureSafeDirectory(Path.Combine(profiles,"default"));
                foreach (string profile in Directory.GetDirectories(profiles))
                    GrantWorldWarIIProfilePoints(profile);
            } finally { if (locked) gate.ReleaseMutex(); }
        }
    }

    internal static void GrantWorldWarIIProfilePoints(string profile) {
        string wallet = SafePath(profile,"marketplace.json");
        string receipt = SafePath(profile,"perseus-welcome-cp-v1.json");
        var serializer = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        Dictionary<string,object> journal = File.Exists(receipt)
            ? serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(receipt)) : null;
        if (journal != null && journal.ContainsKey("complete") && (bool)journal["complete"]) return;
        // Let S2x import legacy achievement saves itself before touching this profile.
        if (!File.Exists(wallet) && File.Exists(Path.Combine(profile,"achievements.json"))) return;
        var state = File.Exists(wallet)
            ? serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(wallet))
            : serializer.Deserialize<Dictionary<string,object>>(
                "{\"schemaVersion\":1,\"achievementState\":\"{\\\"achievements\\\":[],\\\"orderActivations\\\":[]}\",\"currencies\":[],\"inventory\":[],\"processedTransactions\":[],\"nextTransactionSequence\":1}");
        if (Convert.ToInt32(state["schemaVersion"],CultureInfo.InvariantCulture) != 1 ||
            !(state["currencies"] is System.Collections.IList) || !state.ContainsKey("inventory") ||
            !state.ContainsKey("achievementState") || !state.ContainsKey("processedTransactions") ||
            !state.ContainsKey("nextTransactionSequence"))
            throw new IOException("Unsupported WWII wallet format. The existing wallet was left unchanged.");
        var currencies = ((System.Collections.IList)state["currencies"]).Cast<object>().ToList();
        Dictionary<string,object> points = null;
        foreach (var entry in currencies.Cast<Dictionary<string,object>>()) {
            if (Convert.ToInt32(entry["currencyId"],CultureInfo.InvariantCulture) != 2) continue;
            if (points != null) throw new IOException("Duplicate COD Points currency in WWII wallet.");
            points = entry;
        }
        ulong current = points == null ? 0 : Convert.ToUInt64(points["value"],CultureInfo.InvariantCulture);
        if (journal == null) {
            ulong target = checked(current + 100000);
            if (target > UInt32.MaxValue) throw new IOException("WWII COD Points balance would exceed its limit.");
            journal = new Dictionary<string,object> { {"original",current}, {"target",target}, {"complete",false} };
            WriteWorldWarIIWalletFile(receipt,serializer.Serialize(journal));
        }
        ulong original = Convert.ToUInt64(journal["original"],CultureInfo.InvariantCulture);
        ulong expected = Convert.ToUInt64(journal["target"],CultureInfo.InvariantCulture);
        if (expected > UInt32.MaxValue || expected != checked(original + 100000))
            throw new IOException("Invalid WWII welcome points receipt.");
        // A pending receipt makes a crash after replacing the wallet safe to retry.
        if (current != original && current != expected)
            throw new IOException("WWII wallet changed during a pending points grant. Its balance was left unchanged.");
        if (current == original) {
            if (points == null) {
                points = new Dictionary<string,object> { {"currencyId",2} };
                currencies.Add(points);
            }
            points["value"] = expected;
            state["currencies"] = currencies;
            string backup = SafePath(profile,"marketplace.pre-perseus-welcome.json");
            if (File.Exists(wallet) && !File.Exists(backup)) File.Copy(wallet,backup);
            WriteWorldWarIIWalletFile(wallet,serializer.Serialize(state));
        }
        journal["complete"] = true;
        WriteWorldWarIIWalletFile(receipt,serializer.Serialize(journal));
    }

    static void WriteWorldWarIIWalletFile(string path,string text) {
        string temporary = path + ".perseus-" + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temporary,text);
            if (File.Exists(path)) File.Replace(temporary,path,null);
            else File.Move(temporary,path);
        } finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    static void WriteWorldWarIIClientScript(string clientRoot,string resource,string relativePath) {
        string text;
        using (var stream = LauncherContent.Open(resource))
        using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
        WriteWorldWarIIClientText(clientRoot,relativePath,text);
    }

    internal static void WriteWorldWarIIClientText(string clientRoot,string relativePath,string text) {
        string target = SafePath(clientRoot,relativePath);
        if (File.Exists(target)) {
            if (File.ReadAllText(target) == text) return;
            RejectLink(target + ".perseus-original");
            if (!File.Exists(target + ".perseus-original")) File.Copy(target,target + ".perseus-original");
        }
        File.WriteAllText(target + ".part",text);
        if (File.Exists(target)) File.Replace(target + ".part",target,null);
        else File.Move(target + ".part",target);
    }

    internal static void RetireWorldWarIIManagedFile(string root,string relative,string resource,string prefix) {
        string path = SafePath(root,relative);
        if (!File.Exists(path)) return;
        string expected;
        using (var stream = LauncherContent.Open(resource))
        using (var reader = new StreamReader(stream)) expected = reader.ReadToEnd();
        string current = File.ReadAllText(path);
        if (current.Replace("\r\n","\n") != expected.Replace("\r\n","\n") &&
            (prefix == null || !current.StartsWith(prefix,StringComparison.Ordinal))) return;
        string backup = SafePath(root,".perseus-retired/" + Guid.NewGuid().ToString("N") + "/" + relative);
        File.Move(path,backup);
    }

    static async Task CheckWorldWarIIMultiplayerSource(Entry file,CancellationToken token) {
        var checks = DownloadSources(file).Select(async source => {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (var request = new HttpRequestMessage(HttpMethod.Head,source)) {
                timeout.CancelAfter(TimeSpan.FromSeconds(8));
                try {
                    using (var response = await SendDownloadRequest(request,timeout.Token).ConfigureAwait(false))
                        return response.StatusCode == HttpStatusCode.NotFound;
                } catch (OperationCanceledException) {
                    token.ThrowIfCancellationRequested();
                    return false;
                } catch (HttpRequestException) {
                    return false;
                }
            }
        });
        if ((await Task.WhenAll(checks).ConfigureAwait(false)).All(missing => missing))
            throw new IOException("The download provider is missing the required WWII Multiplayer and Zombies file common_mp.ff. " +
                "Retry after the provider restores it, or select an existing WWII installation in PERSEUS.");
    }

    static IEnumerable<string> DownloadSources(Entry file) {
        if (file.ClientFile && file.Revision != null) {
            yield return "https://media.githubusercontent.com/media/CBServers/updater/" + file.Revision + "/updater/" + file.Source +
                String.Join("/",file.Path.Split('/').Select(Uri.EscapeDataString)) + "?" + file.Hash;
            yield return "https://raw.githubusercontent.com/CBServers/updater/" + file.Revision + "/updater/" + file.Source +
                String.Join("/",file.Path.Split('/').Select(Uri.EscapeDataString)) + "?" + file.Hash;
            yield break;
        }
        string encoded = String.Join("/",file.Path.Split('/').Select(Uri.EscapeDataString));
        var mirrors = file.ClientFile ? ClientMirrors
            : file.Source == "ww2_game_files/" ? WorldWarIIMirrors : GameMirrors;
        foreach (var mirror in mirrors) {
            string origin = file.ClientFile && file.Source == "project-bo4/"
                ? mirror.Replace("/main/","/" + ProjectBO4Revision + "/") : mirror;
            yield return origin + file.Source + encoded + "?" + file.Hash;
        }
    }

    static async Task<HttpResponseMessage> SendDownloadRequest(HttpRequestMessage request,CancellationToken token) {
        var response = await Client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        if (request.RequestUri.AbsoluteUri != WorldWarIIFallback ||
            (int)response.StatusCode < 300 || (int)response.StatusCode >= 400) return response;
        using (response) {
            var location = response.Headers.Location;
            if (location == null || !location.IsAbsoluteUri || location.Scheme != Uri.UriSchemeHttps ||
                !location.IsDefaultPort || location.UserInfo.Length != 0 ||
                location.Host != "release-assets.githubusercontent.com")
                throw new HttpRequestException("GitHub returned an unexpected file download address.");
            using (var redirected = new HttpRequestMessage(request.Method,location)) {
                redirected.Headers.Range = request.Headers.Range;
                return await Client.SendAsync(redirected,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            }
        }
    }

    static async Task InstallFiles(string root,Entry[] files,IProgress<InstallProgress> progress,CancellationToken token,bool clientsOnly) {
        foreach (string mirror in GameMirrors.Concat(ClientMirrors))
            ServicePointManager.FindServicePoint(new Uri(mirror)).ConnectionLimit = TransferCount;
        long total = files.Sum(file => file.Size), ready = 0, received = 0;
        int completed = 0, next = -1;
        var gate = new object();
        var counted = new long[files.Length];
        var updateClock = System.Diagnostics.Stopwatch.StartNew();
        Action<int,long,int,bool> report = (index,offset,networkBytes,finished) => {
            lock (gate) {
                ready += offset - counted[index];
                counted[index] = offset;
                received += networkBytes;
                if (finished) completed++;
                if (progress == null || (completed != files.Length && updateClock.ElapsedMilliseconds < 100)) return;
                updateClock.Restart();
                progress.Report(new InstallProgress(ready,total,received,completed,files.Length,files[index].Path));
            }
        };
        EnsureSafeDirectory(root);
        using (var installLock = new FileStream(SafePath(root,clientsOnly ? ".perseus-client.lock" : ".perseus-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        using (var stop = CancellationTokenSource.CreateLinkedTokenSource(token)) {
            var workers = new Task[Math.Min(TransferCount,files.Length)];
            for (int worker = 0; worker < workers.Length; worker++) {
                workers[worker] = Task.Run(async delegate {
                    try {
                        int index;
                        while ((index = Interlocked.Increment(ref next)) < files.Length) {
                            stop.Token.ThrowIfCancellationRequested();
                            int slot = index;
                            var file = files[slot];
                            string path = SafePath(root,file.Destination);
                            if (!Matches(path,file,stop.Token)) {
                                if (clientsOnly && File.Exists(path)) {
                                    string backup = SafePath(root,file.Destination + ".perseus-original");
                                    if (!File.Exists(backup)) File.Copy(path,backup);
                                }
                                await Download(file,path,(offset,count) => report(slot,offset,count,false),stop.Token).ConfigureAwait(false);
                            }
                            report(slot,file.Size,0,true);
                        }
                    } catch {
                        stop.Cancel();
                        throw;
                    }
                });
            }
            await Task.WhenAll(workers).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            foreach (var component in files.Select(file => file.Component).Distinct())
                using (File.Create(SafePath(root,".perseus-" + component))) {}
        }
    }

    static void EnsureSafeDirectory(string path) {
        var parent = Path.GetDirectoryName(path);
        if (!String.IsNullOrEmpty(parent)) EnsureSafeDirectory(parent);
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The install folder contains a redirected directory.");
    }

    static string SafePath(string root,string relative) {
        string path = Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar));
        EnsureSafeDirectory(Path.GetDirectoryName(path));
        RejectLink(path);
        RejectLink(path + ".part");
        return path;
    }

    static void RejectLink(string path) {
        try {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The install folder contains a redirected file.");
        } catch (FileNotFoundException) {}
    }

    static bool Matches(string path,Entry file,CancellationToken token = default(CancellationToken)) {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(path) || new FileInfo(path).Length != file.Size) return false;
        using (var stream = File.OpenRead(path)) {
            byte[] digest;
            if (file.ClientFile) {
                using (var sha = SHA1.Create()) digest = sha.ComputeHash(stream);
            } else {
                var algorithm = Type.GetType("System.IO.Hashing.XxHash3, System.IO.Hashing",true);
                var hasher = Activator.CreateInstance(algorithm);
                var append = algorithm.GetMethod("Append",new[] { typeof(byte[]) });
                var buffer = new byte[1048576];
                int count;
                while ((count = stream.Read(buffer,0,buffer.Length)) > 0) {
                    token.ThrowIfCancellationRequested();
                    var block = buffer;
                    if (count != buffer.Length) {
                        block = new byte[count];
                        Buffer.BlockCopy(buffer,0,block,0,count);
                    }
                    append.Invoke(hasher,new object[] {block});
                }
                digest = (byte[])algorithm.GetMethod("GetCurrentHash",Type.EmptyTypes).Invoke(hasher,null);
                Array.Reverse(digest);
            }
            return String.Equals(BitConverter.ToString(digest).Replace("-",""),file.Hash,StringComparison.Ordinal);
        }
    }
    internal static bool ModHashMatches(string path,long size,string hash,CancellationToken token) {
        if(!Regex.IsMatch(hash??"",@"\A[A-F0-9]{16}\z"))throw new InvalidDataException("Mod checksum missing.");
        return Matches(path,new Entry{Size=size,Hash=hash,ClientFile=false},token);
    }
    internal static HashSet<string> ModProtectedPaths(string game,string[] clients) {
        return new HashSet<string>(ReadEntries(game,clients).Select(file=>file.Destination.Replace('\\','/')),StringComparer.OrdinalIgnoreCase);
    }

    static async Task Download(Entry file,string path,Action<long,int> progress,CancellationToken token) {
        string part = path + ".part";
        Exception lastError = null;
        foreach (var source in DownloadSources(file)) {
            for (int attempt = 0; attempt < 2; attempt++) {
                token.ThrowIfCancellationRequested();
                try {
                    long offset = File.Exists(part) ? new FileInfo(part).Length : 0;
                    if (offset > file.Size || (offset > 0 && offset < 1024 && offset < file.Size && IsLfsPointer(part))) {
                        File.Delete(part);
                        offset = 0;
                    }
                    progress(offset,0);
                    if (file.Size == 0 && !File.Exists(part)) { using (File.Create(part)) {} }
                    while (offset < file.Size) {
                        using (var request = new HttpRequestMessage(HttpMethod.Get,source))
                        using (var idle = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                            idle.CancelAfter(TransferIdleTimeout);
                            if (offset > 0 || (!file.ClientFile && file.Size > RangeChunkSize))
                                request.Headers.Range = new RangeHeaderValue(offset,offset + Math.Min(RangeChunkSize,file.Size - offset) - 1);
                            using (var response = await SendDownloadRequest(request,idle.Token).ConfigureAwait(false))
                            using (idle.Token.Register(response.Dispose)) {
                                response.EnsureSuccessStatusCode();
                                long end = file.Size;
                                if (response.StatusCode == HttpStatusCode.OK) offset = 0;
                                else {
                                    var range = response.Content.Headers.ContentRange;
                                    if (response.StatusCode != HttpStatusCode.PartialContent || range == null ||
                                        range.From != offset || !range.To.HasValue || range.To.Value < offset ||
                                        range.To.Value >= file.Size || range.Length != file.Size)
                                        throw new IOException("The server returned an unexpected file range.");
                                    end = range.To.Value + 1;
                                }
                                var length = response.Content.Headers.ContentLength;
                                if (length.HasValue && length.Value != end - offset)
                                    throw new IOException("The download source returned a different file size than the manifest.");
                                progress(offset,0);
                                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                using (var output = new FileStream(part,offset > 0 ? FileMode.Append : FileMode.Create,
                                    FileAccess.Write,FileShare.None,131072,true)) {
                                    var buffer = new byte[131072];
                                    int count;
                                    while ((count = await input.ReadAsync(buffer,0,buffer.Length,idle.Token).ConfigureAwait(false)) > 0) {
                                        idle.CancelAfter(TransferIdleTimeout);
                                        if (count > end - offset) throw new IOException("The server sent more data than its declared file range.");
                                        await output.WriteAsync(buffer,0,count,token).ConfigureAwait(false);
                                        offset += count;
                                        progress(offset,count);
                                    }
                                }
                                if (offset != end) throw new IOException("The transfer ended early. Downloaded bytes were saved for retry.");
                            }
                        }
                    }
                    if (new FileInfo(part).Length != file.Size) throw new IOException("The transfer ended early.");
                    if (!Matches(part,file,token) || (source == WorldWarIIFallback && !MatchesWorldWarIIFallback(part))) {
                        File.Delete(part);
                        throw new IOException("The file failed its integrity check.");
                    }
                    token.ThrowIfCancellationRequested();
                    if (File.Exists(path)) File.Replace(part,path,null);
                    else File.Move(part,path);
                    return;
                } catch (Exception ex) {
                    token.ThrowIfCancellationRequested();
                    lastError = new IOException(new Uri(source).Host + ": " +
                        (ex is OperationCanceledException || ex is ObjectDisposedException
                            ? "The transfer timed out." : ex.Message),ex);
                }
            }
        }
        throw new IOException("Could not install " + file.Path + ". " + (lastError == null ? "" : lastError.Message),lastError);
    }

    static bool MatchesWorldWarIIFallback(string path) {
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","") == WorldWarIIFallbackSha256;
    }

    static bool IsLfsPointer(string path) {
        const string signature = "version https://git-lfs.github.com/spec/v1";
        using (var stream = File.OpenRead(path)) {
            for (int i = 0; i < signature.Length; i++)
                if (stream.ReadByte() != signature[i]) return false;
            int newline = stream.ReadByte();
            return newline == '\n' || (newline == '\r' && stream.ReadByte() == '\n');
        }
    }

    internal static void DeployClientRuntime(string runtime,string target) {
        if (!Directory.Exists(runtime)) return;
        foreach (var source in Directory.EnumerateFiles(runtime,"*",SearchOption.AllDirectories)) {
            string path = SafePath(target,source.Substring(runtime.Length + 1));
            if (File.Exists(path)) {
                using (var sha = SHA256.Create())
                using (var original = File.OpenRead(path))
                using (var requested = File.OpenRead(source)) {
                    if (sha.ComputeHash(original).SequenceEqual(sha.ComputeHash(requested))) continue;
                }
                if (!File.Exists(path + ".perseus-original")) File.Copy(path,path + ".perseus-original");
            }
            File.Copy(source,path,true);
        }
    }

    internal static void DeployExactWorldWarIIClient(string root,string target) {
        foreach (var file in ReadEntries("ww2",new[] {"s2x"}).Where(entry => entry.ClientFile && entry.Path.StartsWith("data/",StringComparison.Ordinal))) {
            string source = SafePath(root,file.Destination);
            if (!Matches(source,file)) throw new InvalidDataException("The WWII runtime package does not match the upstream manifest: " + file.Path);
            string destination = SafePath(target,file.Path);
            if (Matches(destination,file)) continue;
            string backup = SafePath(target,file.Path + ".perseus-original");
            if (File.Exists(destination) && !File.Exists(backup)) File.Copy(destination,backup);
            File.Copy(source,destination,true);
        }
    }

    internal static void VerifySample(string fixture) {
        var file = ReadEntries("bo2",new[] {"t6"}).Single(entry => entry.Path == "localization.txt");
        if (!Matches(fixture,file)) throw new InvalidDataException("Black Ops II checksum verification failed.");
        string output = fixture + ".verified";
        File.WriteAllBytes(output + ".part",File.ReadAllBytes(fixture).Take(100).ToArray());
        Download(file,output,delegate(long bytes,int count) {},CancellationToken.None).GetAwaiter().GetResult();
        if (!Matches(output,file) || File.Exists(output + ".part")) throw new InvalidDataException("Resume verification failed.");
        string parallel = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fixture)),"parallel-" + Guid.NewGuid().ToString("N"));
        var files = new[] {"first.txt","second.txt"}.Select(destination => new Entry {
            Path = file.Path, Source = file.Source, Destination = destination, Hash = file.Hash,
            Size = file.Size, Component = file.Component
        }).ToArray();
        InstallFiles(parallel,files,null,CancellationToken.None,false).GetAwaiter().GetResult();
        if (files.Any(entry => !Matches(Path.Combine(parallel,entry.Destination),entry)) || !IsInstalled(parallel,"base"))
            throw new InvalidDataException("Parallel transfer verification failed.");
    }
}
