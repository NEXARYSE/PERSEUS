using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class WorldWarIIReloaded {
    // Supplied 1.1.0.0 launcher with the user-approved, same-length replacement
    // of its single '-profile default' string by spaces. No profiles are edited.
    internal const string Hash = "57A0148258ED77165F86E0215EC05404230FE01804EC195EAC32E6371F169578";
    static void Safe(string path) {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(path)); dir != null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Cod Reloaded cannot write through linked folders.");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Cod Reloaded cannot replace a linked file.");
    }
    static string Digest(string path) {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static void Replace(string path,Action<string> write) {
        Safe(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            write(temp);
            if (File.Exists(path)) File.Replace(temp,path,path + ".before-perseus-" + Guid.NewGuid().ToString("N"));
            else File.Move(temp,path);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    internal static string Prepare(string folder) {
        folder = Path.GetFullPath(folder);
        if (!File.Exists(Path.Combine(folder,"s2x.exe"))) throw new IOException("The WWII client is missing. Repair the client first.");
        string root = Path.Combine(folder,".perseus-clients","cod-reloaded");
        string exe = Path.Combine(root,"Cod.Reloaded.exe");
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("Cod.Reloaded")) using (process)
            throw new IOException("Close Cod Reloaded before opening it again through PERSEUS.");
        Safe(exe);
        if (!File.Exists(exe) || Digest(exe) != Hash) Replace(exe,delegate(string temp) {
            using (var resource = LauncherContent.Open("Cod.Reloaded.exe"))
            using (var output = File.Create(temp)) {
                if (resource == null) throw new InvalidDataException("The supplied Cod Reloaded package is missing.");
                resource.CopyTo(output);
            }
            if (new FileInfo(temp).Length != 436224 || Digest(temp) != Hash)
                throw new InvalidDataException("The supplied Cod Reloaded package failed verification.");
        });
        string config = Path.Combine(root,"config.txt");
        Safe(config);
        var lines = File.Exists(config) ? File.ReadAllLines(config).ToList() : new List<string>();
        lines.RemoveAll(line => String.Equals(line.Split(new[] {'='},2)[0].Trim(),"game_folder",StringComparison.OrdinalIgnoreCase));
        lines.Add("game_folder=" + folder);
        string text = String.Join(Environment.NewLine,lines) + Environment.NewLine;
        if (!File.Exists(config) || File.ReadAllText(config) != text)
            Replace(config,temp => File.WriteAllText(temp,text,new UTF8Encoding(false)));
        return exe;
    }
}

partial class Launcher {
    const string WorldWarIIHost = "194.156.89.66";
    const string WorldWarIIServerFeed = "http://194.156.89.66:27080/v1/servers";
    bool PreparingWorldWarII;
    System.Threading.CancellationTokenSource WorldWarIIAuthPending;

    static string DiscordTokenPath { get { return Path.Combine(Folder,"discord-oauth.dpapi"); } }

    async Task<WorldWarIIAuth.JoinInfo> AuthorizeWorldWarII() {
        // No gate is enabled implicitly. The owner currently advertises public, ungated servers.
        string address = Environment.GetEnvironmentVariable("PERSEUS_WWII_GATE_ORIGIN");
        string config = Path.Combine(Folder,"wwii-gate-url.txt");
        if (String.IsNullOrWhiteSpace(address) && File.Exists(config)) address = File.ReadAllText(config).Trim();
        if (String.IsNullOrWhiteSpace(address)) return null;
        Uri gate = WorldWarIIAuth.Gate(address);
        var credentials = WorldWarIIAuth.Load(DiscordTokenPath,Data.DiscordUserId,Data.DiscordClientId);
        if (credentials == null)
            throw new InvalidOperationException("Open Settings, unlink and link Discord again to authorize WWII. Older identity-only links need renewed consent.");
        using (var handler = new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false })
        using (var http = new System.Net.Http.HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) })
        using (var pending = new System.Threading.CancellationTokenSource()) {
            WorldWarIIAuthPending = pending;
            string expectedUser = Data.DiscordUserId;
            string expectedName = (Data.PlayerName ?? "").Trim();
            try {
                var result = await WorldWarIIAuth.Authorize(http,gate,credentials,expectedName,
                    delegate(WorldWarIIAuth.Credentials updated) {
                        if (Data.DiscordUserId != expectedUser || !File.Exists(DiscordTokenPath))
                            throw new OperationCanceledException("Discord was unlinked during WWII authorization.");
                        WorldWarIIAuth.Save(DiscordTokenPath,updated);
                    },pending.Token);
                if (Data.DiscordUserId != expectedUser || !File.Exists(DiscordTokenPath) ||
                    (Data.PlayerName ?? "").Trim() != expectedName)
                    throw new OperationCanceledException("Discord account or player name changed. Try WWII again.");
                return result;
            } finally { WorldWarIIAuthPending = null; }
        }
    }

    static System.Diagnostics.ProcessStartInfo WorldWarIIRuntimeStartInfo(string folder,int mode) {
        if (mode < 0 || mode > 2) throw new ArgumentOutOfRangeException("mode");
        string runtime = Path.Combine(folder,"s2x.exe");
        if (!File.Exists(runtime)) throw new FileNotFoundException("The S2x client is missing. Repair the client first.",runtime);
        string arguments = mode == 0 ? "-singleplayer" : mode == 2 ? "-zombies +zombiesMode 1" : "-multiplayer";
        arguments = "-noupdate " + arguments;
        return new System.Diagnostics.ProcessStartInfo(runtime,arguments) { WorkingDirectory = folder, UseShellExecute = true };
    }

    static void RetireWorldWarIILegacyRules(string root) {
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/ui_scripts/mp/perseus_nexaverse/__init__.lua",
            "ww2-nexaverse-rules.lua","-- Nexaverse client rules, extracted from the user-supplied launcher.");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/ui_scripts/mp/perseus_servers/__init__.lua",
            "ww2-nexaverse-servers.lua","-- PERSEUS retired the community-only visibility filter.");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"ui_scripts/mp/nexaverse/__init__.lua",
            "ww2-nexaverse-rules.lua","-- Nexaverse client rules.");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/scripts/mp/nexaverse_xp.gsc",
            "ww2-nexaverse-xp.gsc","// Nexaverse XP rule:");
        BlackOpsIIInstaller.RetireWorldWarIIManagedFile(root,"data/ui_scripts/mp/patches/unlocks.lua",
            "ww2-unlocks.lua",null);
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
        using (var stream = LauncherContent.Open(resource)) {
            if (stream == null) throw new IOException("Missing WWII client resource: " + resource);
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }
    }

    static string BuildWorldWarIIRules(string playerName,List<ListedServer> servers) {
        string rules = WorldWarIIResource("ww2-nexaverse-rules.lua");
        rules = ReplaceWorldWarIIRuleSection(rules,"-- Server browser:","-- Proven legit player flag",
            WorldWarIIResource("ww2-community-browser.lua"));
        rules = ReplaceWorldWarIIRuleSection(rules,"-- Unlock-all is fully disabled","-- HQ supply-drop rarity",
            "-- Stock S2x Unlocks controls are restored. No unlock dvars or commands are intercepted.\nlocal function nv_force_unlock_off() end\n");
        rules = ReplaceWorldWarIIRuleSection(rules,"local function nv_is_unlocks_menu(name)","-- 100,000 CoD Points:",
            "local function nv_is_unlocks_menu(name) return false end\nlocal function nv_strip_unlocks_tab(menu) end\n");
        return rules
            .Replace("-- __NEXAVERSE_SERVERS_BLOCK__",BuildWorldWarIIBrowserRows(servers))
            .Replace("-- __NEXAVERSE_PRESTIGE_BLOCK__","nv_base_name = " + WorldWarIILuaString(
                String.IsNullOrWhiteSpace(playerName) ? "" : playerName))
            .Replace("-- __NEXAVERSE_NAME_BLOCK__",String.IsNullOrWhiteSpace(playerName) ? "" :
                "if Engine and Engine.SetDvarString then pcall(Engine.SetDvarString, \"name\", \"" +
                EscapeWorldWarIILua(playerName) + "\") end")
            .Replace("-- __NEXAVERSE_CONNECT_BLOCK__","local function nv_try_connect() end\nlocal function nv_poll_connect() end")
            .Replace("-- __NEXAVERSE_LEGIT_BLOCK__","");
    }

    static string ReplaceWorldWarIIRuleSection(string rules,string start,string end,string replacement) {
        int first = rules.IndexOf(start,StringComparison.Ordinal);
        int last = first < 0 ? -1 : rules.IndexOf(end,first + start.Length,StringComparison.Ordinal);
        if (first < 0 || last < 0) throw new InvalidDataException("The WWII policy template changed; verify the launcher update.");
        return rules.Substring(0,first) + replacement + "\n" + rules.Substring(last);
    }

    static string BuildAuthorizedWorldWarIIRules(string playerName,List<ListedServer> servers,WorldWarIIAuth.JoinInfo authorization) {
        string rules = BuildWorldWarIIRules(playerName,servers);
        if (authorization == null) return rules;
        // Replace only the source template's defaults, using server-confirmed values.
        return rules.Replace("local nv_quad_eligible = false","local nv_quad_eligible = " + (authorization.Quad ? "true" : "false"))
            .Replace("local nv_legit_matches = 0","local nv_legit_matches = " + authorization.Matches.ToString(CultureInfo.InvariantCulture));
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

    Task PrepareWorldWarII(string root,int mode,string gameFolder) {
        if (mode == 0) return Task.FromResult(0);
        // Nexaverse is hidden; do not require its optional authorization to use community servers.
        if (IsDisposed) throw new OperationCanceledException();
        if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0)
            throw new IOException("Close WWII before starting it again.");
        BlackOpsIIInstaller.WriteWorldWarIIClientText(gameFolder,"s2x/ui_scripts/mp/nexaverse/__init__.lua",BuildWorldWarIIRules(Data.PlayerName,new List<ListedServer>()));
        BlackOpsIIInstaller.WriteWorldWarIIClientText(root,"data/scripts/mp/nexaverse_xp.gsc",WorldWarIIResource("ww2-nexaverse-xp.gsc"));
        return Task.FromResult(0);
    }
}
