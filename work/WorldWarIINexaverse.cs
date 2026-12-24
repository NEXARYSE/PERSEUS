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
    const string WorldWarIIPublicFeed = "https://servers.cbservers.dev/v1/servers?game=s2x";
    bool PreparingWorldWarII;

    static List<ListedServer> MergeWorldWarIIServers(List<ListedServer> publicServers,List<ListedServer> nexaverseServers) {
        // Prefer public discovery rows for duplicate addresses; retain dedicated
        // feed entries that have not appeared in public discovery yet.
        return (publicServers ?? new List<ListedServer>()).Concat(nexaverseServers ?? new List<ListedServer>())
            .GroupBy(server => server.Address,StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToList();
    }

    static async Task<List<ListedServer>> FetchWorldWarIIServerSource(bool dedicated) {
        try {
            string json = await PlayerCountsClient.GetStringAsync(dedicated ? WorldWarIIServerFeed : WorldWarIIPublicFeed);
            return dedicated ? ReadWorldWarIIServers(json) : ReadServerList(json);
        } catch (System.Net.Http.HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (FormatException) { return null; }
        catch (ArgumentException) { return null; }
        catch (InvalidCastException) { return null; }
        catch (KeyNotFoundException) { return null; }
    }

    static async Task<List<ListedServer>> FetchAllWorldWarIIServers() {
        var sources = await Task.WhenAll(FetchWorldWarIIServerSource(false),FetchWorldWarIIServerSource(true));
        if (sources.All(source => source == null)) throw new System.Net.Http.HttpRequestException("WWII discovery sources are unavailable.");
        return MergeWorldWarIIServers(sources[0],sources[1]);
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
