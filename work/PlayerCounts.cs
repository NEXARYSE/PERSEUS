using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    static readonly HttpClient PlayerCountsClient = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
    static readonly Dictionary<string,string> PublicGameIds = new Dictionary<string,string> {
        {"cod1","cod1"}, {"coduo","coduo"}, {"cod2","cod2x"}, {"cod4","cod4x"}, {"waw","t4"}, {"mw2","iw4x"},
        {"bo1","t5"}, {"mw3","iw5"}, {"bo2","t6"}, {"ghosts","iw6x"}, {"aw","s1x"},
        {"bo3","boiii"}, {"iw","iw7-mod"}, {"mwr","h1-mod"}, {"ww2","s2x"}, {"bo4","bo4"}, {"hmw","hmw-mod"}
    };
    Dictionary<string,long> ServerCounts = new Dictionary<string,long>();
    Dictionary<string,long> LauncherCounts = new Dictionary<string,long>();
    Timer PlayerCountsTimer;
    bool FetchingPublicCounts;
    DateTime LastPublicCountPoll;
    DateTime LastBattleCatPoll;
    bool FetchingBattleCatCount;
    static readonly HttpClient SteamChartsClient = new HttpClient {
        Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 2097152
    };
    readonly Dictionary<string,DateTime> SteamChartsPolls = new Dictionary<string,DateTime>();
    long? ColdWarPlayers;
    internal static long ReadSteamChartsPlayers(string html,DateTimeOffset now) {
        var match = Regex.Match(html ?? "",@"<div\s+class=""app-stat"">\s*<span\s+class=""num"">([0-9,]+)</span>\s*<br\s*/?>\s*playing\s*<abbr\s+class=""timeago""\s+title=""([^""]+)""",RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1));
        long count; DateTimeOffset at;
        if (!match.Success || !Int64.TryParse(match.Groups[1].Value,NumberStyles.AllowThousands,CultureInfo.InvariantCulture,out count) || count < 0 ||
            !DateTimeOffset.TryParse(match.Groups[2].Value,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at) ||
            at > now.AddMinutes(5) || at < now.AddHours(-2)) throw new FormatException("Current player count is unavailable or outdated.");
        return count;
    }
    async Task<long?> FetchSteamChartsPlayers(string appId) {
        if (appId != "1985810" && appId != "2000950") throw new ArgumentException("Unknown player-count source.");
        try {
            return ReadSteamChartsPlayers(await SteamChartsClient.GetStringAsync("https://steamcharts.com/app/"+appId),DateTimeOffset.UtcNow);
        } catch (HttpRequestException) {} catch (TaskCanceledException) {} catch (FormatException) {} catch (RegexMatchTimeoutException) {}
        return null;
    }
    bool SteamChartsPollDue(string appId) {
        DateTime last;
        if (SteamChartsPolls.TryGetValue(appId,out last) && DateTime.UtcNow-last < TimeSpan.FromSeconds(60)) return false;
        SteamChartsPolls[appId] = DateTime.UtcNow; return true;
    }
    async Task RefreshColdWarCount() {
        if (SteamChartsPollDue("1985810")) ColdWarPlayers = await FetchSteamChartsPlayers("1985810");
    }
    void UpdateColdWarBadge(Panel card) {
        var badge = card.Controls.OfType<PlayerCountBadge>().FirstOrDefault(); if (badge == null) return;
        if (ColdWarPlayers.HasValue && !Offline) badge.SetCount(ColdWarPlayers.Value,InterfaceCulture);
        else badge.SetUnavailable();
        badge.Location = new Point(11,10); badge.Visible = true;
        NavigationHints.SetToolTip(badge,null);
    }

    void AddPlayerBadges(Panel card,CatalogGame game) {
        card.Tag = game.Id;
        if (game.ColdWar) {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"Live player count") {BackColor=Color.FromArgb(29,30,28)});
            UpdateColdWarBadge(card); return;
        }
        if (game.Id == "mw2019") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"Live player count") {BackColor=Color.FromArgb(29,30,28)});
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(255,157,45),"In launcher") {BackColor=Color.FromArgb(29,30,28)});
            UpdateModernWarfareBadges(card);return;
        }
        if (game.Id == "swbf2") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"KYBER Discord online members") {BackColor=Color.FromArgb(29,30,28)});
            UpdateKyberDiscordBadge(card);return;
        }
        if (game.Id == "bfv") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"TONGA Battlefield V players") {BackColor=Color.FromArgb(29,30,28)});
            UpdateMarneVBadge(card);return;
        }
        if (game.Id == "bf1") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"MARNE players") {BackColor=Color.FromArgb(29,30,28)});
            UpdateMarneBadge(card);return;
        }
        if (game.Id == "bf4") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"Warsaw Revamped players") {BackColor=Color.FromArgb(29,30,28)});
            UpdateWarsawBadge(card);return;
        }
        if (game.Id == "bf3") {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"VU combined players and servers") {BackColor=Color.FromArgb(29,30,28)});
            UpdateVeniceBadges(card);return;
        }
        if (game.BattleCat) {
            card.Controls.Add(new PlayerCountBadge(Color.FromArgb(63,198,92),"Official server players") {BackColor=Color.FromArgb(29,30,28)});
            UpdateBattleCatBadge(card); return;
        }
        if (!PublicGameIds.ContainsKey(game.Id)) return;
        var servers = new PlayerCountBadge(Color.FromArgb(63,198,92),T("In public servers")) {
            BackColor = Color.FromArgb(29,30,28)
        };
        var launcher = new PlayerCountBadge(Color.FromArgb(255,157,45),T("In launcher")) {
            BackColor = servers.BackColor
        };
        card.Controls.AddRange(new Control[] {servers,launcher});
        UpdatePlayerBadges(card);
    }

    void UpdatePlayerBadges(Panel card) {
        if (Equals(card.Tag,"cw")) {UpdateColdWarBadge(card);return;}
        if (Equals(card.Tag,"mw2019")) {UpdateModernWarfareBadges(card);return;}
        if (Equals(card.Tag,"swbf2")) {UpdateKyberDiscordBadge(card);return;}
        if (Equals(card.Tag,"bfv")) {UpdateMarneVBadge(card);return;}
        if (Equals(card.Tag,"bf1")) {UpdateMarneBadge(card);return;}
        if (Equals(card.Tag,"bf4")) {UpdateWarsawBadge(card);return;}
        if (Equals(card.Tag,"xdefiant")) {UpdateBattleCatBadge(card);return;}
        if (Equals(card.Tag,"bf3")) {UpdateVeniceBadges(card);return;}
        string serviceId;
        if (!PublicGameIds.TryGetValue((string)card.Tag,out serviceId)) return;
        long servers,launcher;
        ServerCounts.TryGetValue(serviceId,out servers);
        LauncherCounts.TryGetValue(serviceId,out launcher);
        var badges = card.Controls.OfType<PlayerCountBadge>().ToArray();
        SetPlayerBadge(badges[0],servers);
        SetPlayerBadge(badges[1],launcher);
        badges[0].Location = new Point(11,10);
        badges[1].Location = new Point(servers > 0 ? badges[0].Right + 3 : 11,10);
    }

    void SetPlayerBadge(PlayerCountBadge badge,long count) {
        badge.SetCount(count,InterfaceCulture);
        badge.Visible = !Offline && count > 0;
        NavigationHints.SetToolTip(badge,badge.AccessibleName);
    }

    void StartPlayerCountPolling() {
        if (Offline) return;
        if (PlayerCountsTimer == null) {
            PlayerCountsTimer = new Timer { Interval = 1000 };
            PlayerCountsTimer.Tick += delegate { PollPublicPlayerCounts(); };
            Disposed += delegate { PlayerCountsTimer.Dispose(); };
        }
        PlayerCountsTimer.Start();
    }

    async void PollPublicPlayerCounts() {
        if ((RenderedPage != "Library" && (RenderedPage != "Servers" || (ServerGame != null && !UsesClientServerBrowser(ServerGame)))) ||
            Offline) {
            PlayerCountsTimer.Stop();
            return;
        }
        if (!Visible || WindowState == FormWindowState.Minimized) return;
        PollBattleCatPlayers();
        if (FetchingPublicCounts || DateTime.UtcNow - LastPublicCountPoll < TimeSpan.FromSeconds(30)) return;
        FetchingPublicCounts = true;
        LastPublicCountPoll = DateTime.UtcNow;
        try {
            var veniceRefresh = RefreshPlayerFeed(RefreshVeniceCount);
            var warsawRefresh = RefreshPlayerFeed(RefreshWarsawCount);
            var marneRefresh = RefreshPlayerFeed(RefreshMarneCount);
            var marneVRefresh = RefreshPlayerFeed(RefreshMarneVCount);
            var kyberRefresh = RefreshPlayerFeed(RefreshKyberDiscordCount);
            var modernWarfareRefresh = RefreshPlayerFeed(RefreshModernWarfareCount);
            var coldWarRefresh = RefreshPlayerFeed(RefreshColdWarCount);
            var results = await Task.WhenAll(FetchPublicCounts("servers","/v1/player-counts",true),
                FetchPublicCounts("social","/v1/stats",false));
            if (results[0] != null) ServerCounts = results[0];
            if (results[1] != null) LauncherCounts = results[1];
            RepaintPlayerCounts();
            try {
                var ww2 = await FetchWorldWarIICommunityServers();
                ServerCounts["s2x"] = ww2.Sum(server => (long)server.Players);
            } catch (HttpRequestException) { ServerCounts.Remove("s2x"); }
            catch (TaskCanceledException) { ServerCounts.Remove("s2x"); }
            catch (FormatException) { ServerCounts.Remove("s2x"); }
            catch (ArgumentException) { ServerCounts.Remove("s2x"); }
            catch (InvalidOperationException) { ServerCounts.Remove("s2x"); }
            await veniceRefresh;
            await warsawRefresh;
            await marneRefresh;
            await marneVRefresh;
            await kyberRefresh;
            await modernWarfareRefresh;
            await coldWarRefresh;
            RepaintPlayerCounts();
        } finally { FetchingPublicCounts = false; }
    }

    async void PollBattleCatPlayers() {
        if (FetchingBattleCatCount || DateTime.UtcNow-LastBattleCatPoll<TimeSpan.FromSeconds(10)) return;
        FetchingBattleCatCount=true; LastBattleCatPoll=DateTime.UtcNow;
        try { await RefreshBattleCatCount(); }
        finally { FetchingBattleCatCount=false; RepaintPlayerCounts(); }
    }

    async Task RefreshPlayerFeed(Func<Task> refresh) {
        try { await refresh(); }
        catch (HttpRequestException) {} catch (TaskCanceledException) {}
        catch (ArgumentException) {} catch (InvalidOperationException) {} catch (FormatException) {} catch (System.IO.IOException) {}
        finally { RepaintPlayerCounts(); }
    }

    void RepaintPlayerCounts() {
        if (IsDisposed || Offline || Pages == null) return;
        if (RenderedPage == "Servers") RefreshServerOverview();
        if (RenderedPage != "Library") return;
        foreach (var card in Pages.Controls.OfType<Panel>().SelectMany(grid => grid.Controls.OfType<WallpaperPanel>()))
            UpdatePlayerBadges(card);
    }

    static async Task<Dictionary<string,long>> FetchPublicCounts(string service,string path,bool servers) {
        foreach (var domain in new[] {"cbservers.dev","cbservers.xyz"}) {
            try {
                string json = await PlayerCountsClient.GetStringAsync("https://" + service + "." + domain + path).ConfigureAwait(false);
                return ReadPublicCounts(json,servers);
            } catch (HttpRequestException) {} catch (TaskCanceledException) {}
            catch (ArgumentException) {} catch (InvalidOperationException) {} catch (FormatException) {}
        }
        return null;
    }

    internal static Dictionary<string,long> ReadPublicCounts(string json,bool servers) {
        var data = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        object aggregate;
        if (data == null || !data.TryGetValue(servers ? "games" : "launcher",out aggregate) ||
            !(aggregate is Dictionary<string,object>)) throw new FormatException("Player totals are missing.");
        var counts = new Dictionary<string,long>();
        foreach (var game in (Dictionary<string,object>)aggregate) {
            object value = game.Value;
            if (servers) {
                var entry = value as Dictionary<string,object>;
                if (entry == null || !entry.TryGetValue("players",out value)) continue;
            }
            if (value is int && (int)value >= 0) counts.Add(game.Key,(int)value);
        }
        return counts;
    }
}

sealed class PlayerCountBadge : Control {
    static readonly Font BadgeFont = new Font("Consolas",11,FontStyle.Bold,GraphicsUnit.Pixel);
    readonly Color Dot;
    readonly string Mode;
    string Value = "—";
    bool Unavailable, Stale;

    public PlayerCountBadge(Color dot,string mode) {
        Dot = dot;
        Mode = mode;
        Size = new Size(35,23);
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
        DoubleBuffered = true;
    }

    public void SetCount(long count,CultureInfo culture,bool stale = false) {
        Unavailable=false;Stale=stale;
        Value = count.ToString("N0",culture)+(stale?"*":"");
        AccessibleName = Mode + " · " + Value+(stale?" · last verified":"");
        Width = 22 + TextRenderer.MeasureText(Value,BadgeFont,Size.Empty,TextFormatFlags.NoPadding).Width;
        Invalidate();
    }
    public void SetPartialCount(long count,CultureInfo culture,bool stale = true) {
        Unavailable=false;Stale=stale;Value=count.ToString("N0",culture)+"+";
        AccessibleName=Mode+" · at least "+count.ToString("N0",culture)+" · partial live total";
        Width=22+TextRenderer.MeasureText(Value,BadgeFont,Size.Empty,TextFormatFlags.NoPadding).Width;Invalidate();
    }
    public void SetUnavailable() {
        Unavailable=true;Stale=false;Value="—";AccessibleName=Mode+" · unavailable";
        Width=35;Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) {
        using (var paint = new SolidBrush(Unavailable?Color.Gray:Stale?Color.FromArgb(255,180,60):Dot)) e.Graphics.FillRectangle(paint,8,9,6,6);
        TextRenderer.DrawText(e.Graphics,Value,BadgeFont,new Rectangle(19,0,Width-19,Height),
            Color.White,TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
