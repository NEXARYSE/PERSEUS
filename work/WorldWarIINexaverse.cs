using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class Launcher {
    const string WorldWarIIHost = "194.156.89.66";
    const string WorldWarIIServerFeed = "http://194.156.89.66:27080/v1/servers";
    bool PreparingWorldWarII;

    const string WorldWarIIReloadedFeed = "https://raw.githubusercontent.com/alwaysbeast99-blip/nexaverse-ww2-updates/main/nexaverse-updates/latest.json";

    sealed class WorldWarIIReloadedRelease {
        public string version { get; set; }
        public string file { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
    }

    static WorldWarIIReloadedRelease ReadWorldWarIIReloadedRelease(string json) {
        var release = new JavaScriptSerializer().Deserialize<WorldWarIIReloadedRelease>(json);
        Version version;
        if (release == null || release.file != "WWII-Reloaded.exe" ||
            !System.Text.RegularExpressions.Regex.IsMatch(release.version ?? "",@"\A[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Version.TryParse(release.version,out version) || version < new Version(1,0,26) ||
            release.size <= 0 || release.size > 128 * 1024 * 1024 ||
            !System.Text.RegularExpressions.Regex.IsMatch(release.sha256 ?? "",@"\A[a-fA-F0-9]{64}\z"))
            throw new InvalidDataException("The WWII Reloaded update feed is invalid.");
        return release;
    }

    static string WorldWarIIReloadedPath() {
        return Path.Combine(Folder,"ExternalClients","WWII-Reloaded","WWII-Reloaded.exe");
    }

    static Uri WorldWarIIReloadedDownload(WorldWarIIReloadedRelease release) {
        return new Uri("https://github.com/alwaysbeast99-blip/nexaverse-ww2-updates/releases/download/v" +
            release.version + "/WWII-Reloaded.exe");
    }

    static async Task EnsureWorldWarIIReloaded(string path,WorldWarIIReloadedRelease release,IProgress<long> progress) {
        string digest = "sha256:" + release.sha256;
        string directory = Path.GetDirectoryName(path);
        EnsureWorldWarIIReloadedDirectory(directory);
        RejectWorldWarIIReloadedLink(path);
        if (File.Exists(path) && new FileInfo(path).Length == release.size && UpdateHashMatches(path,digest)) return;
        string stage = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try {
            await DownloadLauncherUpdate(WorldWarIIReloadedDownload(release),new GitHubAsset {
                name = release.file, state = "uploaded", size = release.size, digest = digest
            },stage,progress);
            RejectWorldWarIIReloadedLink(path);
            if (File.Exists(path)) File.Replace(stage,path,null); else File.Move(stage,path);
        } finally { if (File.Exists(stage)) File.Delete(stage); }
    }

    static void RejectWorldWarIIReloadedLink(string path) {
        if ((File.Exists(path) || Directory.Exists(path)) &&
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The WWII Reloaded folder contains a redirected path.");
    }

    static void EnsureWorldWarIIReloadedDirectory(string directory) {
        string parent = Path.GetDirectoryName(directory);
        if (!String.IsNullOrEmpty(parent)) EnsureWorldWarIIReloadedDirectory(parent);
        if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
        RejectWorldWarIIReloadedLink(directory);
    }

    static void RetireWorldWarIIManagedRules(string root) {
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/ui_scripts/mp/perseus_nexaverse/__init__.lua",
            "ww2-nexaverse-rules.lua","-- Nexaverse client rules, extracted from the user-supplied launcher.");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/ui_scripts/mp/perseus_servers/__init__.lua",
            "ww2-nexaverse-servers.lua","-- PERSEUS retired the community-only visibility filter.");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/scripts/mp/nexaverse_xp.gsc",
            "ww2-nexaverse-xp.gsc",null);
    }

    async void StartWorldWarIIReloaded() {
        if (PreparingWorldWarII) return;
        if (Offline) { Error("WWII Reloaded needs an internet connection to check its current build and sign in.",null); return; }
        if (CatalogDownload != null) { Error("Finish or cancel the current installation before opening WWII Reloaded.",null); return; }
        if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0) {
            Error("Close WWII before opening WWII Reloaded.",null); return;
        }
        if (System.Diagnostics.Process.GetProcessesByName("WWII-Reloaded").Length != 0) {
            Error("WWII Reloaded is already open. Continue in its window.",null); return;
        }
        PreparingWorldWarII = true;
        using (var dialog = CatalogDialog("WWII Reloaded",520,230)) {
            dialog.ControlBox = false;
            var status = Copy("Checking the official WWII Reloaded update feed...",10,Ink);
            status.SetBounds(24,85,470,32);
            var progress = new System.Windows.Forms.ProgressBar { Minimum = 0, Maximum = 100,
                Bounds = new System.Drawing.Rectangle(24,125,470,24) };
            var description = Copy("WWII Reloaded manages installation, Discord sign-in and game updates. Select your existing WWII folder there to reuse its files.",9,Muted);
            description.MaximumSize = new System.Drawing.Size(470,0);
            description.Location = new System.Drawing.Point(24,165);
            dialog.Controls.AddRange(new System.Windows.Forms.Control[] {status,progress,description});
            dialog.Show(this);
            try {
                string json;
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                    json = await http.GetStringAsync(WorldWarIIReloadedFeed);
                var release = ReadWorldWarIIReloadedRelease(json);
                string path = WorldWarIIReloadedPath();
                status.Text = "Preparing WWII Reloaded " + release.version + "...";
                await EnsureWorldWarIIReloaded(path,release,new Progress<long>(bytes => {
                    if (!progress.IsDisposed) progress.Value = (int)Math.Min(100,bytes * 100 / release.size);
                }));
                if (IsDisposed) return;
                // Retire only known PERSEUS-managed scripts; leave profiles and
                // game files for the upstream launcher to manage.
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"s2x");
                RetireWorldWarIIManagedRules(appData);
                var game = LauncherCatalog.Single(entry => entry.WorldWarII);
                string installed = CatalogFolder(game);
                if (Directory.Exists(installed)) RetireWorldWarIIManagedRules(Path.Combine(installed,".perseus-clients","s2x"));
                dialog.Close();
                OpenTarget(path,"--portable");
                ShowPage();
            } catch (Exception ex) {
                if (!IsDisposed) Error("Could not open the official WWII Reloaded launcher.",ex);
            } finally { PreparingWorldWarII = false; dialog.Close(); }
        }
    }

    // The Nexaverse feed uses numeric IDs and a separate game port, unlike the public feed.
    static List<ListedServer> ReadWorldWarIIServers(string json) {
        var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        object rows;
        if (root == null || !root.TryGetValue("servers",out rows) || !(rows is object[]))
            throw new FormatException("Nexaverse server list is missing.");
        var result = new List<ListedServer>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in ((object[])rows).OfType<Dictionary<string,object>>()) {
            object online;
            if (!row.TryGetValue("online",out online) || !(online is bool) || !(bool)online) continue;
            int port = ServerNumber(row,"port");
            string address = ServerText(row,"address");
            if (address.Length == 0) address = WorldWarIIHost + ":" + port.ToString(CultureInfo.InvariantCulture);
            string[] parts = address.Split(':');
            IPAddress ip;
            if (parts.Length != 2 || parts[0] != WorldWarIIHost || !IPAddress.TryParse(parts[0],out ip) ||
                !Int32.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out port) || port < 1 || port > 65535) continue;
            address = WorldWarIIHost + ":" + port.ToString(CultureInfo.InvariantCulture);
            string name = ServerText(row,"name"), label = ServerText(row,"label");
            if (!IsNexaverseServer(name)) continue;
            if (!seen.Add(address)) continue;
            string mode = ServerText(row,"mode"), type = ServerText(row,"gametype");
            result.Add(new ListedServer {
                Address = address, Name = name + (label.Length == 0 ? "" : " | " + label),
                Map = ServerText(row,"map"), Mode = mode.IndexOf("zombie",StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("zombie",StringComparison.OrdinalIgnoreCase) >= 0 ? "ZM" : "MP",
                GameType = type.ToUpperInvariant(), GameTypeLabel = mode.Length > 0 ? mode : label.Length > 0 ? label : type,
                Region = "", Ping = -1, Bots = Math.Max(0,ServerNumber(row,"bots")),
                Players = Math.Max(0,ServerNumber(row,"players")), Capacity = Math.Max(0,ServerNumber(row,"maxPlayers")),
                Badge = "OFFICIAL", Note = "Nexaverse", FeaturedRank = -1
            });
        }
        return result;
    }

    static string WorldWarIIResource(string resource) {
        using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream(resource)) {
            if (stream == null) throw new IOException("Missing WWII client resource: " + resource);
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }
    }

    static string BuildWorldWarIIRules(string playerName,List<ListedServer> servers) {
        // The allowlist is the same dedicated Nexaverse host used by the uploaded launcher.
        // Do not invent a verified-match count or reset an existing player's progression.
        return WorldWarIIResource("ww2-nexaverse-rules.lua")
            .Replace("-- __NEXAVERSE_SERVERS_BLOCK__",BuildWorldWarIIBrowserRows(servers))
            .Replace("-- __NEXAVERSE_PRESTIGE_BLOCK__","nv_base_name = " + WorldWarIILuaString(
                String.IsNullOrWhiteSpace(playerName) ? "" : playerName))
            .Replace("-- __NEXAVERSE_NAME_BLOCK__",String.IsNullOrWhiteSpace(playerName) ? "" :
                "if Engine and Engine.SetDvarString then pcall(Engine.SetDvarString, \"name\", \"" +
                EscapeWorldWarIILua(playerName) + "\") end")
            .Replace("-- __NEXAVERSE_CONNECT_BLOCK__","local function nv_try_connect() end")
            .Replace("-- __NEXAVERSE_LEGIT_BLOCK__","");
    }

    static string WorldWarIILuaString(string value) { return "\"" + EscapeWorldWarIILua(value ?? "") + "\""; }

    static string BuildWorldWarIIBrowserRows(List<ListedServer> servers) {
        var block = new StringBuilder("nv_allowed_server_hosts[\"" + WorldWarIIHost + "\"] = true\n");
        if (servers == null || servers.Count == 0) return block.ToString();
        var labels = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(WorldWarIIResource("ww2-map-labels.json"));
        foreach (var server in servers) {
            string map;
            if (!labels.TryGetValue(server.Map ?? "",out map)) map = server.Map;
            long clients = Math.Min(Int32.MaxValue,(long)server.Players + server.Bots);
            string status = server.Capacity > 0 && server.Players >= server.Capacity ? "Full" : "Joinable";
            block.Append("nv_allowed_server_addresses[").Append(WorldWarIILuaString(server.Address)).Append("] = true\n")
                .Append("nv_browser_servers[#nv_browser_servers + 1] = { address = ").Append(WorldWarIILuaString(server.Address))
                .Append(", hostname = ").Append(WorldWarIILuaString(server.Name))
                .Append(", map = ").Append(WorldWarIILuaString(map))
                .Append(", mapReference = ").Append(WorldWarIILuaString(server.Map))
                .Append(", gametype = ").Append(WorldWarIILuaString(server.GameTypeLabel ?? server.GameType))
                .Append(", clients = ").Append(clients.ToString(CultureInfo.InvariantCulture))
                .Append(", bots = ").Append(server.Bots.ToString(CultureInfo.InvariantCulture))
                .Append(", maxClients = ").Append(server.Capacity.ToString(CultureInfo.InvariantCulture))
                .Append(", ping = 0, status = ").Append(WorldWarIILuaString(status))
                .Append(", online = true, favorite = true, headquarters = false, mode = ")
                .Append(WorldWarIILuaString(server.Mode.ToLowerInvariant())).Append(" }\n");
        }
        return block.ToString();
    }

    static string EscapeWorldWarIILua(string value) {
        var output = new StringBuilder();
        foreach (char character in value) {
            if (character == '\\' || character == '"') output.Append('\\').Append(character);
            else if (character < 32 || character == 127) output.Append(' ');
            else output.Append(character);
        }
        return output.ToString();
    }

    static void WriteWorldWarIIFavorites(string root,List<ListedServer> servers) {
        foreach (string mode in new[] {"mp","zm"}) {
            string path = "server_favorites_" + mode + ".txt";
            string full = Path.Combine(root,path);
            var favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(full)) foreach (string line in File.ReadAllLines(full)) {
                string value = line.Trim();
                if (value.Length > 0) favorites.Add(value);
            }
            foreach (var server in servers.Where(server => server.Mode == (mode == "zm" ? "ZM" : "MP")))
                favorites.Add(server.Address);
            BlackOpsIIInstaller.WriteWorldWarIIClientText(root,path,String.Join(Environment.NewLine,favorites.OrderBy(value => value)) + Environment.NewLine);
        }
    }

    async Task PrepareWorldWarII(string root,int mode) {
        if (mode == 0) return;
        var servers = new List<ListedServer>();
        if (!Offline) {
            try {
                servers = ReadWorldWarIIServers(await PlayerCountsClient.GetStringAsync(WorldWarIIServerFeed));
                if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0)
                    throw new IOException("Close WWII before starting it again.");
                WriteWorldWarIIFavorites(root,servers);
            } catch (System.Net.Http.HttpRequestException) { /* Existing favorites still work during a feed outage. */ }
            catch (TaskCanceledException) {}
            catch (FormatException) {}
            catch (ArgumentException) {}
        }
        if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0)
            throw new IOException("Close WWII before starting it again.");
        BlackOpsIIInstaller.WriteWorldWarIIClientText(root,"data/ui_scripts/mp/perseus_nexaverse/__init__.lua",BuildWorldWarIIRules(Data.PlayerName,servers));
        BlackOpsIIInstaller.WriteWorldWarIIClientText(root,"data/scripts/mp/nexaverse_xp.gsc",WorldWarIIResource("ww2-nexaverse-xp.gsc"));
    }
}
