using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using CancellationToken = System.Threading.CancellationToken;
using CancellationTokenSource = System.Threading.CancellationTokenSource;
using System.Web.Script.Serialization;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyVersion(LauncherBuild.Version)]
[assembly: System.Reflection.AssemblyFileVersion(LauncherBuild.Version)]
[assembly: System.Reflection.AssemblyInformationalVersion(LauncherBuild.Version)]
[assembly: System.Reflection.AssemblyProduct("PERSEUS")]
[assembly: System.Reflection.AssemblyTitle("PERSEUS")]

static class LauncherBuild {
    public const string Version = "1.0.76";
}

public class LauncherData {
    public List<GamePlacement> GamePlacements = new List<GamePlacement>();
    public string BlackOpsIIPath, ProfileHandle, ProfileAbout, ProfileGame, ProfileColour, ProfileAvatarUrl, ServerFavorites;
    public string DiscordUsername, DiscordUserId, DiscordClientId, FriendIds, Target, LastPlayed, PlayerName, Theme;
    public bool DisableDiscordPresence;
    public bool BattleCatDiscordNoticeSeen;
    public bool CloseOnPlay, Amber;
    public bool MinimizeOnPlay, ReduceMotion, OfflineMode;
    public string Language, InterfaceTheme, SidebarMode;
    public bool UseSteamInstall;
    public List<Lobby> Lobbies = new List<Lobby>();
}
public class Lobby {
    public string Name, Details, Link;
}
partial class Launcher : Form {
    static readonly Font BrandFont = new Font("Segoe UI",10,FontStyle.Bold);
    static readonly Font NavFont = new Font("Segoe UI",10);
    static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Coldfront");
    static string State = Path.Combine(Folder, "launcher.xml");
    static XmlSerializer Serializer = new XmlSerializer(typeof(LauncherData));
    const string DiscordCommunityInvite = "https://discord.gg/mRCkgZvRvb";
    const string DefaultInterfaceTheme = "Tactical Black Ops";
    LauncherData Data = new LauncherData { InterfaceTheme = DefaultInterfaceTheme };
    readonly bool OfflineSession;
    bool Offline { get { return OfflineSession || Data.OfflineMode; } }
    const string SteamAppId = "1985810";
    const string SteamGameExecutable = "BlackOpsColdWar.exe";
    const string SteamRunUrl = "steam://rungameid/" + SteamAppId;
    string SteamInstallFolder;
    Label GameLinkText;
    Timer GameStatusTimer;
    Button HomeAction;

    sealed class SteamInstallSnapshot {
        public string Folder;
        public long Downloaded, Total;
    }
    bool LinkedGame { get { return Data.UseSteamInstall ? SteamInstallFolder != null : File.Exists(Data.Target); } }
    readonly Color Ink = Color.FromArgb(239,238,230);
    Color Muted { get { return Tactical ? Color.FromArgb(149,156,130) : Dark ? Color.FromArgb(170,170,170) : Color.FromArgb(155,160,182); } }
    bool LimeTactical { get { return Data.InterfaceTheme == "Tactical Modern Warfare"; } }
    bool Tactical { get { return Data.InterfaceTheme == DefaultInterfaceTheme || LimeTactical; } }
    bool Dark { get { return Data.InterfaceTheme == "Dark"; } }
    bool NavyDark { get { return Data.InterfaceTheme == "Navy Dark"; } }
    Color Base { get { return Tactical ? Color.FromArgb(10,12,10) : Dark ? Color.FromArgb(26,26,26) : Color.FromArgb(10,10,15); } }
    Color Card { get { return Tactical ? Color.FromArgb(21,22,21) : Dark ? Color.FromArgb(42,42,42) : Color.FromArgb(27,27,38); } }
    Color TileColor { get { return Tactical ? Color.FromArgb(28,30,28) : Dark ? Color.FromArgb(34,34,34) : Color.FromArgb(34,34,46); } }
    Color BorderColor { get { return Tactical ? Color.FromArgb(43,44,41) : Dark ? Color.FromArgb(51,51,51) : Color.FromArgb(57,57,73); } }
    Color NeutralButton { get { return Tactical ? Color.FromArgb(36,38,36) : Dark ? Color.FromArgb(51,51,51) : Color.FromArgb(43,43,57); } }
    Color Accent { get { if (Tactical) return LimeTactical ? Color.FromArgb(164,210,51) : Color.FromArgb(255,160,46);
        if (Dark) return Color.FromArgb(0,120,212);
        if (NavyDark) return Color.FromArgb(108,99,255);
        switch (Data.Theme) {
            case "Indigo": return Color.FromArgb(108,99,255);
            case "Amber": return Color.FromArgb(255,160,46);
            case "Violet": case "Red": return Color.FromArgb(222,120,102);
            case "Graphite": return Color.FromArgb(200,190,173);
            case "Ice": case "Copper": return Color.FromArgb(200,150,100);
            default: return Color.FromArgb(108,99,255);
        } } }
    Color AccentEnd { get {
        if (LimeTactical) return Color.FromArgb(134,176,34);
        if (Tactical) return Color.FromArgb(224,132,23);
        if (Dark) return Color.FromArgb(16,110,190);
        if (Accent == Color.FromArgb(108,99,255)) return Color.FromArgb(74,63,204);
        return Surface.Blend(Accent,Color.Black,.21f);
    } }
    ContentPanel Body;
    ScrollHost PageHost;
    Panel Sidebar;
    Panel SidebarFrame;
    Panel SidebarBadge;
    PictureBox SidebarIcon;
    Label SidebarName, SidebarCredit;
    Label SidebarSubtitle;
    LauncherButton HelpShortcut;
    Label TitleWordmark;
    Panel WindowTitleBar;
    Button MaximizeWindowButton;
    ToolTip NavigationHints;
    bool UpdatingSidebar;
    readonly Dictionary<string,LauncherButton> NavigationButtons = new Dictionary<string,LauncherButton>();
    string RenderedPage;
    bool Fitting;
    FlowLayoutPanel Pages;
    string Page = "Launch";
    string StartupError;

    [STAThread] static void Main(string[] args) {
        // This single-file .NET Framework build defaults to legacy HTTPS protocols.
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        if (args.Length == 5 && args[0] == "--apply-update") {
            Environment.Exit(ApplyDownloadedUpdate(args[1],args[2],args[3],args[4]));
            return;
        }
        BlackOpsIIInstaller.EnableEmbeddedHasher();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 2 && args[0] == "--import-content") { LauncherContent.ImportArchive(args[1]); return; }
        if (!LauncherContent.EnsureReady(HasFlag(args,"--offline") || HasFlag(args,"-offline"))) return;
        if (args.Length == 2 && args[0] == "--verify-bo2") {
            BlackOpsIIInstaller.VerifySample(args[1]);
            return;
        }
        if (args.Length >= 2 && args[0] == "--self-test") {
            HostedSelfTest = true;
            Version availableVersion;
            var releaseDownload = ReadReleaseDownload("{\"tag_name\":\"v1.2.3\",\"assets\":[{\"name\":\"PERSEUS.exe\",\"state\":\"uploaded\"}]}",
                out availableVersion);
            if (availableVersion != new Version(1,2,3) ||
                releaseDownload.AbsoluteUri != "https://github.com/NEXARYSE/PERSEUS/releases/download/v1.2.3/PERSEUS.exe")
                Environment.Exit(132);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            if (CenteredWindowBounds(new Rectangle(-1080,40,1080,760),new Size(1280,800)) != new Rectangle(-1080,40,1080,760)) Environment.Exit(73);
            Folder = args[1];
            State = Path.Combine(Folder,"launcher.xml");
            using (Launcher probe = new Launcher()) {
                probe.StartPosition = FormStartPosition.Manual;
                probe.Location = new Point(-20000,-20000);
                probe.ClientSize = new Size(1920,1000);
                probe.Show();
                var horizon = LauncherCatalog.Single(game => game.Horizon);
                var wwiiReloaded = LauncherCatalog.Single(game => game.WorldWarII);
                if (!wwiiReloaded.DirectDownload || wwiiReloaded.Executables.Length != 3 ||
                    wwiiReloaded.ClientModes.Any(client => client != "s2x.exe")) Environment.Exit(205);
                var wwiiFixture = Path.Combine(Folder,"WWII-linked-fixture");
                Directory.CreateDirectory(wwiiFixture);
                File.WriteAllText(Path.Combine(wwiiFixture,"s2_mp64_ship.exe"),"base-game fixture");
                probe.StoreGamePlacement(wwiiReloaded,wwiiFixture,1);
                if (!probe.CatalogModeReady(wwiiReloaded,1) || !probe.CatalogReady(wwiiReloaded)) Environment.Exit(206);
                using (var reloaded = new Launcher()) {
                    if (reloaded.CatalogFolder(wwiiReloaded) != wwiiFixture || !reloaded.CatalogReady(wwiiReloaded)) Environment.Exit(207);
                }
                File.WriteAllText(Path.Combine(wwiiFixture,".perseus-install.lock"),"");
                if (probe.CatalogReady(wwiiReloaded)) Environment.Exit(208);
                File.WriteAllText(Path.Combine(wwiiFixture,".perseus-base"),"");
                File.WriteAllText(Path.Combine(wwiiFixture,".perseus-mp"),"");
                if (!probe.CatalogReady(wwiiReloaded)) Environment.Exit(209);
                probe.Data.GamePlacements.Remove(probe.GamePlacementFor(wwiiReloaded));
                probe.Save();
                if (!horizon.DirectDownload || probe.CatalogActionLabel(horizon,false) != "Install") Environment.Exit(201);
                Func<string> horizonDestination;
                Func<string[]> horizonSelection;
                using (var install = probe.CreateInstallOptions(horizon,out horizonDestination,out horizonSelection)) {
                    if (horizonDestination() != "" || ((Button)install.AcceptButton).Enabled ||
                        !horizonSelection().OrderBy(value => value).SequenceEqual(new[] {"base","hmw"})) Environment.Exit(202);
                    install.ShowInTaskbar = false;
                    install.StartPosition = FormStartPosition.Manual;
                    install.Location = new Point(-20000,-20000);
                    install.Show();
                    Application.DoEvents();
                    using (var image = new Bitmap(install.Width,install.Height)) {
                        install.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                        image.Save(Path.Combine(Folder,"Horizon-install.png"));
                    }
                }
                var horizonFixture = Path.Combine(Folder,"Horizon-fixture");
                Directory.CreateDirectory(horizonFixture);
                File.WriteAllText(Path.Combine(horizonFixture,"h1_mp64_ship.exe"),"fixture");
                File.WriteAllText(Path.Combine(horizonFixture,"hmw-mod.exe"),"fixture");
                File.WriteAllText(Path.Combine(horizonFixture,".perseus-base"),"");
                File.WriteAllText(Path.Combine(horizonFixture,".perseus-install.lock"),"");
                var horizonPlacement = new GamePlacement { Id = "hmw", Folder = horizonFixture };
                probe.Data.GamePlacements.Add(horizonPlacement);
                if (probe.CatalogReady(horizon)) Environment.Exit(203);
                File.WriteAllText(Path.Combine(horizonFixture,".perseus-hmw"),"");
                if (!probe.CatalogReady(horizon)) Environment.Exit(204);
                probe.Data.GamePlacements.Remove(horizonPlacement);
                if (!probe.Tactical || probe.Data.InterfaceTheme != DefaultInterfaceTheme ||
                    probe.Pages.Controls.OfType<WallpaperPanel>().Count() != 1)
                    Environment.Exit(78);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Home-fresh.png"));
                }
                probe.Data.InterfaceTheme = "Navy Gradient";
                probe.Data.SidebarMode = "Expanded";
                probe.Data.Theme = "Indigo";
                probe.Data.FriendIds = "Example#123";
                if (!probe.SaveContacts(new List<string> {"Example#123","#123456"})) Environment.Exit(8);
                probe.Data.Language = "Русский";
                if (probe.T("Settings") != "Настройки") Environment.Exit(3);
                probe.Data.PlayerName = "Local test";
                probe.NavigationButtons["Library"].PerformClick();
                var libraryGrid = probe.Pages.Controls.OfType<Panel>().Single(panel => panel.Controls.OfType<WallpaperPanel>().Any());
                var covers = libraryGrid.Controls.OfType<WallpaperPanel>().ToArray();
                Func<string,WallpaperPanel> coverById = id => covers.Single(cover => Equals(cover.Tag,id));
                if (!covers.Select(cover => (string)cover.Tag).SequenceEqual(new[] {
                    "cod1","coduo","halo2","cod2","cod4","waw","mw2r","mw2","bfbc2","bo1","bf3","mw3","bo2","bf4","ghosts","aw","bo3","bf1","tf2","iw","mwr","ww2","swbf2","bo4","bfv","hmw","mw2019","cw","mw2023","xdefiant"
                }) || covers[0].Controls.OfType<PlayerCountBadge>().Count() != 2 ||
                    coverById("bo2").Controls.OfType<PlayerCountBadge>().Count() != 2 ||
                    coverById("cw").Controls.OfType<PlayerCountBadge>().Any() ||
                    !coverById("mw2019").Controls.OfType<Button>().First().Enabled ||
                    !coverById("cw").Controls.OfType<Button>().First().Enabled ||
                    coverById("cw").Controls.OfType<Button>().First().Text != probe.T("Setup") ||
                    !coverById("bf1").Controls.OfType<Button>().First().Enabled ||
                    coverById("bf1").Controls.OfType<Button>().First().Text != probe.T("Setup") ||
                    !coverById("bf3").Controls.OfType<Button>().First().Enabled ||
                    coverById("bf3").Controls.OfType<Button>().First().Text != probe.T("Setup") ||
                    !coverById("xdefiant").Controls.OfType<Button>().First().Enabled ||
                    coverById("xdefiant").Controls.OfType<Button>().First().Text != probe.T("Install") ||
                    !coverById("hmw").Controls.OfType<Button>().First().Enabled ||
                    coverById("hmw").Controls.OfType<PlayerCountBadge>().Count() != 2 ||
                    !coverById("mwr").Controls.OfType<Button>().First().Enabled ||
                    coverById("mwr").Controls.OfType<Button>().First().Text != probe.T("Install") ||
                    coverById("mwr").Controls.OfType<PlayerCountBadge>().Count() != 2 ||
                    !coverById("mw2r").Controls.OfType<Button>().First().Enabled ||
                    coverById("mw2r").Controls.OfType<PlayerCountBadge>().Any() ||
                    LauncherCatalog.Single(game => game.Id == "waw").Executables.Length != 3 ||
                    LauncherCatalog.Single(game => game.Id == "mw2").Executables.Length != 2 ||
                    BlackOpsIIInstaller.GetSize("bo2",new[] {"t6"},new[] {"sp","dlc"}) <= BlackOpsIIInstaller.GetSize("bo2",new[] {"t6"},new string[0]))
                    Environment.Exit(101);
                var allTab = probe.Pages.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<LauncherButton>().First();
                if (covers.Where(cover => !Equals(cover.Tag,"bf3") && !Equals(cover.Tag,"bf4") && !Equals(cover.Tag,"bf1")).Take(14).Select(cover => cover.Controls.OfType<LauncherButton>().Single())
                    .Any(button => !button.Enabled || !button.Primary || button.BackColor != allTab.BackColor))
                    Environment.Exit(120);
                foreach (var game in LauncherCatalog.Where(entry => entry.DirectDownload))
                    if (BlackOpsIIInstaller.GetSize(game.Id,game.Clients,BlackOpsIIInstaller.GetComponents(game.Id)
                        .Select(component => component.Id).ToArray()) <= 0) Environment.Exit(102);
                probe.ServerCounts = ReadPublicCounts("{\"games\":{\"cod2x\":{\"players\":464}}}",true);
                probe.LauncherCounts = ReadPublicCounts("{\"launcher\":{\"cod2x\":1}}",false);
                probe.UpdatePlayerBadges(coverById("cod2"));
                var counts = coverById("cod2").Controls.OfType<PlayerCountBadge>().ToArray();
                if (counts.Length != 2 || !counts[0].AccessibleName.EndsWith("464") ||
                    !counts[1].AccessibleName.EndsWith("1") || !counts[1].Visible) Environment.Exit(108);
                probe.ServerCounts.Clear();
                probe.UpdatePlayerBadges(coverById("cod2"));
                if (counts[0].Visible || counts[1].Left != 11) Environment.Exit(111);
                probe.LauncherCounts.Clear();
                var mwiii=LauncherCatalog.Single(game=>game.Id=="mw2023");
                var mwiiiCard=coverById("mw2023");
                var mwiiiAction=mwiiiCard.Controls.OfType<LauncherButton>().Single();
                if(!mwiii.ComingSoon || mwiii.DirectDownload || probe.CatalogReady(mwiii) || !mwiiiAction.Enabled ||
                    mwiiiAction.Text!=probe.T("Setup") || mwiiiCard.Cursor!=Cursors.Hand || CatalogClientLabel(mwiii)!="Lumen" || mwiiiCard.Controls.OfType<PlayerCountBadge>().Any() || HasPublicServerFeed(mwiii) ||
                    mwiii.Logo==null || mwiii.Hero==null || LauncherCatalog.Single(game=>game.Id=="mw3").ComingSoon)
                    throw new InvalidOperationException("MWIII 2023 must expose archive setup and Lumen without claiming game-launch readiness, player counts, or a public feed.");
                using(var comingShot=new Bitmap(mwiiiCard.Width,mwiiiCard.Height)) {
                    mwiiiCard.DrawToBitmap(comingShot,new Rectangle(Point.Empty,comingShot.Size));
                    comingShot.Save(Path.Combine(Folder,"mw2023-archive-setup.png"));
                }
                probe.ServerCounts["s2x"]=0;
                probe.LauncherCounts["s2x"]=2;
                var wwiiCard=coverById("ww2");
                probe.UpdatePlayerBadges(wwiiCard);
                var wwiiBadges=wwiiCard.Controls.OfType<PlayerCountBadge>().ToArray();
                if(!wwiiBadges[0].Visible || !wwiiBadges[0].AccessibleName.EndsWith("0") ||
                    !wwiiBadges[1].Visible || wwiiBadges[1].Left<=wwiiBadges[0].Right)
                    throw new InvalidOperationException("WWII must display a verified zero with separate launcher-count spacing.");
                using(var zeroShot=new Bitmap(wwiiCard.Width,wwiiCard.Height)) {
                    wwiiCard.DrawToBitmap(zeroShot,new Rectangle(Point.Empty,zeroShot.Size));
                    zeroShot.Save(Path.Combine(Folder,"ww2-zero-count.png"));
                }
                probe.ServerCounts.Remove("s2x");
                probe.LauncherCounts.Remove("s2x");
                probe.UpdatePlayerBadges(wwiiCard);
                if(!wwiiBadges[0].Visible || !wwiiBadges[0].AccessibleName.EndsWith("unavailable") || wwiiBadges[1].Visible)
                    throw new InvalidOperationException("WWII must distinguish unavailable data from zero and hide an absent launcher count.");
                var parsedServers = ReadServerList("{\"servers\":[{\"id\":\"203.0.113.5:28960\",\"name\":\"Fixture\",\"mode\":\"mp\",\"players\":2,\"maxPlayers\":16},{\"id\":\"bad address\"}]}");
                if (parsedServers.Count != 1 || parsedServers[0].Players != 2 || parsedServers[0].Mode != "MP") Environment.Exit(113);
                var libraryTabs = probe.Pages.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().ToArray();
                if (libraryTabs.Length != 3) Environment.Exit(114);
                libraryTabs[1].PerformClick();
                if (probe.LibraryFilter != 1) Environment.Exit(115);
                probe.Pages.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().First().PerformClick();
                probe.NavigationButtons["Launch"].PerformClick();
                var homeSections = probe.Pages.Controls.Cast<Control>().ToArray();
                if (!(homeSections.Last() is SettingsTile) ||
                    !homeSections[homeSections.Length - 2].Text.Equals(probe.T("Welcome to PERSEUS"),StringComparison.CurrentCultureIgnoreCase))
                    Environment.Exit(112);
                foreach (string destination in new [] {"Library","Help","Settings"}) {
                    if (destination == "Help") {
                        probe.Data.SidebarMode = "Compact";
                        probe.UpdateSidebarLayout();
                    }
                    var welcomeLinks = probe.Pages.Controls.OfType<SettingsTile>().Last().Controls.OfType<LinkLabel>().Single();
                    var link = welcomeLinks.Links.Cast<LinkLabel.Link>().Single(item => Equals(item.LinkData,destination));
                    string label = destination == "Help" ? "?" : destination;
                    if (welcomeLinks.Text.Substring(link.Start,link.Length) != label || !link.Enabled)
                        Environment.Exit(129);
                    typeof(LinkLabel).GetMethod("OnLinkClicked",System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic).Invoke(welcomeLinks,new object[] {new LinkLabelLinkClickedEventArgs(link)});
                    if (probe.RenderedPage != destination) Environment.Exit(130);
                    probe.Data.SidebarMode = "Expanded";
                    probe.NavigationButtons["Launch"].PerformClick();
                }
                var showcase = probe.Pages.Controls.OfType<WallpaperPanel>().Single();
                var dots = showcase.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<FeaturedDot>().ToArray();
                if (dots.Length != LauncherCatalog.Length || !dots[0].SelectedSlide ||
                    LauncherCatalog[probe.FeaturedGame].Id != "cod1") Environment.Exit(109);
                dots.Last().PerformClick();
                if (dots[0].SelectedSlide || !dots.Last().SelectedSlide || probe.FeaturedGame != LauncherCatalog.Length-1 ||
                    !ReferenceEquals(showcase,probe.Pages.Controls.OfType<WallpaperPanel>().Single())) Environment.Exit(110);
                probe.NavigationButtons["Settings"].PerformClick();
                probe.Data.MinimizeOnPlay = true;
                probe.Data.ReduceMotion = true;
                probe.WriteLog("Test entry");
                probe.Data.Lobbies.Add(new Lobby { Name = "Test lobby", Link = "https://example.com" });
                if (!probe.Save()) Environment.Exit(1);
                bool nativeWindowStayedVisible = true;
                int monitoredLayouts = 0;
                LayoutEventHandler monitorWindow = delegate {
                    monitoredLayouts++;
                    nativeWindowStayedVisible &= IsWindowVisible(probe.Handle);
                };
                probe.Layout += monitorWindow;
                probe.NavigationButtons["Library"].PerformClick();
                probe.NavigationButtons["Settings"].PerformClick();
                probe.Data.SidebarMode = "Compact";
                probe.UpdateSidebarLayout();
                probe.Data.SidebarMode = "Expanded";
                probe.UpdateSidebarLayout();
                probe.Layout -= monitorWindow;
                if (monitoredLayouts == 0 || !nativeWindowStayedVisible) Environment.Exit(126);
                foreach (string page in new [] {"Launch","Library","Friends","Install","Settings"}) { probe.Page = page; probe.ShowPage(); Application.DoEvents();
                    using (var screenshot = new Bitmap(probe.Width, probe.Height)) {
                        probe.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
                        screenshot.Save(Path.Combine(Folder,page + ".png"));
                    } }
                using (Launcher reload = new Launcher()) {
                    if (!reload.Data.FriendIds.Contains("#123456") || !reload.Data.FriendIds.Contains("Example#123") || reload.Data.Language != "Русский" || reload.Page != "Launch" || reload.FeaturedGame != 0 || reload.Data.Theme != "Indigo" || reload.Data.InterfaceTheme != "Navy Gradient" || reload.Data.PlayerName != "Local test" || !reload.Data.MinimizeOnPlay || !reload.Data.ReduceMotion || !File.ReadAllText(LogPath).Contains("Test entry") || reload.Data.Lobbies.Count != 1 || reload.Data.Lobbies[0].Name != "Test lobby") Environment.Exit(2);
                }
                string[] languages = { "English","Español","Français","Русский" };
                string[] expected = { "Settings","Ajustes","Paramètres","Настройки" };
                string[] closeNames = { "Close window","Cerrar ventana","Fermer la fenêtre","Закрыть окно" };
                probe.Page = "Settings";
                for (int index = 0; index < languages.Length; index++) {
                    probe.Data.Language = languages[index];
                    probe.Data.LastPlayed = "2026-12-17T20:00:00.0000000-06:00";
                    string lastLaunch = probe.LastLaunchText();
                    if (lastLaunch == probe.Data.LastPlayed || (index != 0 && lastLaunch.Contains("PM")))
                        Environment.Exit(66);
                    probe.Data.LastPlayed = "legacy date";
                    if (probe.LastLaunchText() != "legacy date") Environment.Exit(67);
                    probe.Data.LastPlayed = null;
                    foreach (int width in new [] { 840,1280 }) {
                        probe.ClientSize = new Size(width,650);
                        probe.ShowPage();
                        Application.DoEvents();
                        if (probe.NavigationButtons["Settings"].Text != expected[index] ||
                            probe.WindowTitleBar.Controls.OfType<Button>().Single(button => Equals(button.Tag,"Close window")).AccessibleName != closeNames[index])
                            Environment.Exit(9);
                        var localizedMaintenance = probe.Pages.Controls.OfType<SettingsSurface>().Single(section => Equals(section.Tag,"Maintenance"));
                        var strip = localizedMaintenance.Controls.OfType<Panel>().Single();
                        var localizedTools = (FlowLayoutPanel)strip.Controls[0];
                        if (localizedTools.Right > strip.ClientSize.Width || localizedTools.Controls.Cast<Control>().Any(button => button.Right > localizedTools.ClientSize.Width))
                            Environment.Exit(53);
                        using (var shot = new Bitmap(probe.Width,probe.Height)) {
                            probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                            shot.Save(Path.Combine(Folder,"Settings-" + index + "-" + width + ".png"));
                        }
                    }
                }
                probe.Data.ReduceMotion = false;
                probe.ShowPage();
                int bottomOffset = probe.Body.ScrollRange;
                probe.Body.ScrollWheel(-120);
                var scrollClock = Stopwatch.StartNew();
                while (scrollClock.ElapsedMilliseconds < 350) {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(4);
                }
                if (SystemInformation.MouseWheelScrollLines != 0 &&
                    (probe.Body.ScrollOffset <= 0 || probe.Body.ScrollOffset >= bottomOffset))
                    Environment.Exit(60);
                probe.Body.ScrollWheel(120);
                scrollClock.Restart();
                while (scrollClock.ElapsedMilliseconds < 350) {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(4);
                }
                if (probe.Body.ScrollOffset != 0) Environment.Exit(61);
                int scrollEvents = 0;
                probe.Body.ScrollPositionChanged += delegate { scrollEvents++; };
                probe.Body.ScrollWheel(-120);
                if (SystemInformation.MouseWheelScrollLines != 0 && (scrollEvents != 1 || probe.Body.ScrollOffset == 0))
                    Environment.Exit(69);
                probe.Body.ScrollWheel(120);
                if (probe.Body.ScrollOffset != 0 || probe.Pages.Top != 0) Environment.Exit(70);
                var scrollbar = probe.PageHost.Controls[0];
                SendMessage(scrollbar.Handle,0x0201,new IntPtr(1),new IntPtr(6 | (20 << 16)));
                SendMessage(scrollbar.Handle,0x0200,new IntPtr(1),new IntPtr(6 | ((scrollbar.Height - 1) << 16)));
                SendMessage(scrollbar.Handle,0x0202,IntPtr.Zero,new IntPtr(6 | ((scrollbar.Height - 1) << 16)));
                if (probe.Body.ScrollOffset != probe.Body.ScrollRange ||
                    probe.Pages.Top != -probe.Body.ScrollOffset) Environment.Exit(71);
                probe.Body.ScrollTo(0);
                var maintenanceControl = probe.Pages.Controls.OfType<SettingsSurface>()
                    .Single(section => Equals(section.Tag,"Maintenance")).Controls.OfType<Panel>().Single().Controls[0].Controls[0];
                maintenanceControl.Focus();
                Application.DoEvents();
                Point focusedPosition = probe.Body.PointToClient(maintenanceControl.PointToScreen(Point.Empty));
                if (!maintenanceControl.Focused || focusedPosition.Y < 0 ||
                    focusedPosition.Y + maintenanceControl.Height > probe.Body.ClientSize.Height) Environment.Exit(72);
                probe.Body.ScrollTo(0);
                probe.Data.ReduceMotion = true;
                probe.ShowPage();
                var playerTile = probe.Pages.Controls.OfType<SettingsSurface>().First().Controls.OfType<SettingsTile>().First();
                var editButton = playerTile.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<LauncherButton>().Last();
                editButton.Focus();
                Application.DoEvents();
                if (!playerTile.Highlighted) Environment.Exit(75);
                probe.NavigationButtons["Settings"].Focus();
                Application.DoEvents();
                if (playerTile.Highlighted) Environment.Exit(76);
                var keyMessage = Message.Create(probe.Handle,0x0100,IntPtr.Zero,IntPtr.Zero);
                if (!probe.ProcessCmdKey(ref keyMessage,Keys.PageDown) || probe.Body.ScrollOffset == 0 ||
                    !probe.ProcessCmdKey(ref keyMessage,Keys.PageUp) || probe.Body.ScrollOffset != 0 ||
                    !probe.ProcessCmdKey(ref keyMessage,Keys.End) || probe.Body.ScrollOffset != probe.Body.ScrollRange ||
                    !probe.ProcessCmdKey(ref keyMessage,Keys.Home) || probe.Body.ScrollOffset != 0) Environment.Exit(96);
                var playerEditor = playerTile.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Panel>()
                    .Single().Controls.OfType<TextBox>().Single();
                playerEditor.Focus();
                probe.ProcessCmdKey(ref keyMessage,Keys.End);
                if (!playerEditor.Focused || probe.Body.ScrollOffset != 0) Environment.Exit(97);
                probe.NavigationButtons["Settings"].Focus();
                string originalDisplayName = probe.Data.PlayerName;
                var saveNameButton = playerTile.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<LauncherButton>().First();
                if (saveNameButton.Enabled || !playerEditor.ReadOnly) Environment.Exit(102);
                editButton.PerformClick();
                if (!saveNameButton.Enabled || playerEditor.ReadOnly || editButton.Text != probe.T("Cancel"))
                    Environment.Exit(103);
                playerEditor.Text = "Discard this";
                editButton.PerformClick();
                if (!playerEditor.ReadOnly || saveNameButton.Enabled || playerEditor.Text != originalDisplayName ||
                    probe.Data.PlayerName != originalDisplayName) Environment.Exit(104);
                editButton.PerformClick();
                playerEditor.Text = "  Saved display name  ";
                saveNameButton.PerformClick();
                if (probe.Data.PlayerName != "Saved display name")
                    Environment.Exit(105);
                using (var profileReload = new Launcher())
                    if (profileReload.Data.PlayerName != "Saved display name") Environment.Exit(106);
                probe.Data.PlayerName = originalDisplayName;
                probe.ShowPage();
                var maintenancePanel = probe.Pages.Controls.OfType<SettingsSurface>().Single(section => Equals(section.Tag,"Maintenance"));
                if (maintenancePanel.Height != 137 || maintenancePanel.Controls.OfType<Panel>().Single().Controls[0].Controls.Count != 4)
                    Environment.Exit(52);
                probe.Body.ScrollTo(probe.Body.ScrollRange);
                probe.PageHost.RefreshTrack();
                if (probe.Body.ScrollOffset <= 0 || probe.Body.ScrollRange == 0 ||
                    !probe.PageHost.Controls[0].Visible) Environment.Exit(12);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    if (shot.GetPixel(shot.Width-10,shot.Height-30).ToArgb() != Color.FromArgb(44,44,59).ToArgb()) Environment.Exit(46);
                    shot.Save(Path.Combine(Folder,"Maintenance.png"));
                }
                probe.Body.ScrollTo(0);
                using (var sample = probe.Action("",delegate {},true))
                using (var image = new Bitmap(140,40)) {
                    sample.AutoSize = false;
                    sample.Size = image.Size;
                    sample.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                    if (image.GetPixel(12,12).ToArgb() == image.GetPixel(126,28).ToArgb()) Environment.Exit(45);
                }
                probe.ClientSize = new Size(1920,1000);
                probe.Data.Language = "English";
                probe.Data.SidebarMode = "Compact";
                probe.Page = "Settings";
                probe.ShowPage();
                if (NavyVisual.ColorAt(0,0) != Color.FromArgb(26,26,46) ||
                    NavyVisual.ColorAt(.55,.55) != Color.FromArgb(10,10,15) ||
                    NavyVisual.ColorAt(1,1) != Color.FromArgb(7,7,12)) Environment.Exit(44);
                using (var toggle = (FlowLayoutPanel)probe.ToggleSetting("Reduce motion",true,delegate {})) {
                    var toggles = toggle.Controls.OfType<LauncherButton>().ToArray();
                    if (toggle.GetPreferredSize(Size.Empty) != new Size(110,35) ||
                        toggles[0].Primary || !toggles[1].Primary || !toggles.All(button => button.Segmented))
                        Environment.Exit(58);
                }
                var settingsCard = probe.Pages.Controls.OfType<SettingsSurface>().First();
                Point settingsOrigin = probe.PointToClient(settingsCard.PointToScreen(Point.Empty));
                if (settingsOrigin != new Point(126,171) || settingsOrigin.X + settingsCard.Width != 1868) Environment.Exit(40);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Settings-reference-size.png"));
                }
                probe.Data.Language = "Русский";
                probe.Data.SidebarMode = "Expanded";
                probe.Page = "Friends";
                probe.ShowPage();
                var friendsCard = probe.Pages.Controls.OfType<Panel>().First();
                Point friendsOrigin = probe.PointToClient(friendsCard.PointToScreen(Point.Empty));
                if (friendsOrigin.X != 296 || friendsOrigin.X + friendsCard.Width != 1878) Environment.Exit(41);
                var homeNav = probe.NavigationButtons["Launch"];
                var sidebarHome = probe.PointToClient(homeNav.PointToScreen(new Point(0,homeNav.Height/2)));
                if (sidebarHome.Y != 163 || probe.SidebarIcon.Size != new Size(44,44)) Environment.Exit(47);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Friends-reference-size.png"));
                }
                string savedFriends = probe.Data.FriendIds;
                probe.Data.FriendIds = "";
                probe.Data.Language = "English";
                probe.ShowPage();
                var onboarding = probe.Pages.Controls.OfType<SettingsTile>().Single();
                if (onboarding.Height != 129) Environment.Exit(48);
                onboarding.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().First().PerformClick();
                var editor = probe.Pages.Controls.OfType<SettingsTile>().Single();
                Application.DoEvents();
                if (!editor.Visible || editor.Size != new Size(440,360)) Environment.Exit(106);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Friends-create.png"));
                }
                var inputs = editor.Controls.OfType<Panel>().SelectMany(frame => frame.Controls.OfType<TextBox>()).ToArray();
                inputs.Single(input => input.AccessibleName == "Handle").Text = "sample_handle";
                inputs.Single(input => input.AccessibleName == "Display name").Text = "Sample Player";
                editor.Controls.OfType<Button>().First().PerformClick();
                if (probe.Data.ProfileHandle != "sample_handle" || probe.FriendView != FriendsView.Main) Environment.Exit(93);
                var identity = probe.Pages.Controls.OfType<SettingsTile>().First().Controls.OfType<ProfileAvatar>().Single();
                if (identity.Initial != "S" || ProfileAvatar.GetInitial("  Élodie") != "É") Environment.Exit(107);
                var friendRow = probe.Pages.Controls.OfType<Panel>().Single(panel => panel.Controls.OfType<Panel>().Any(frame => frame.Controls.OfType<TextBox>().Any()));
                var friendEditor = friendRow.Controls.OfType<Panel>().Single().Controls.OfType<TextBox>().Single();
                var saveFriend = friendRow.Controls.OfType<Button>().Single();
                friendEditor.Text = "#12345";
                saveFriend.PerformClick();
                if (!String.IsNullOrEmpty(probe.Data.FriendIds)) Environment.Exit(94);
                const string newFriend = "@sample_friend";
                friendEditor.Text = "sample_friend";
                saveFriend.PerformClick();
                if (probe.Data.FriendIds != newFriend) Environment.Exit(95);
                probe.Data.ProfileHandle = null;
                probe.Data.Language = "Русский";
                probe.Data.FriendIds = savedFriends;
                probe.Data.InterfaceTheme = "Tactical Black Ops";
                probe.FeaturedGame = Array.FindIndex(LauncherCatalog,game => game.ColdWar);
                probe.Page = "Launch";
                probe.ShowPage();
                Application.DoEvents();
                if (!probe.Tactical || !probe.NavigationButtons["Launch"].Tactical ||
                    probe.NavigationButtons["Launch"].BackColor != Color.FromArgb(255,160,46)) Environment.Exit(11);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Tactical.png"));
                }
                probe.Data.SidebarMode = "Compact";
                probe.ShowPage();
                var tacticalBanner = probe.Pages.Controls.OfType<WallpaperPanel>().First();
                var heroAction = probe.HomeAction;
                if (tacticalBanner.Height != 380 || heroAction.Right != tacticalBanner.Width - 32 ||
                    heroAction.Text != probe.T("Setup") || !heroAction.Enabled || probe.SidebarFrame.Width != 84 ||
                    CatalogClientLabel(LauncherCatalog[probe.FeaturedGame]) != "T9") Environment.Exit(49);
                if (probe.MaximizeWindowButton.Text != "\uE922" || probe.MaximizeWindowButton.Width != 36 ||
                    probe.WindowTitleBar.Padding.Right != 15) Environment.Exit(54);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Tactical-reference-size.png"));
                }
                using (var windowControlProbe = new Launcher()) {
                    windowControlProbe.Data.InterfaceTheme = "Tactical Black Ops";
                    windowControlProbe.ShowPage();
                    windowControlProbe.ToggleMaximize();
                    if (windowControlProbe.WindowState != FormWindowState.Maximized ||
                        windowControlProbe.MaximizeWindowButton.Text != "\uE923" ||
                        windowControlProbe.WindowTitleBar.Height != 34 || windowControlProbe.SidebarFrame.Padding.Left != 6) Environment.Exit(55);
                    windowControlProbe.Show();
                    Application.DoEvents();
                    var maximizedInset = windowControlProbe.SidebarFrame.Padding;
                    var minimizeButton = windowControlProbe.WindowTitleBar.Controls.OfType<Button>()
                        .Single(button => Equals(button.Tag,"Minimize window"));
                    var center = new Point(minimizeButton.Width/2,minimizeButton.Height/2);
                    var titleBarPoint = new Point(minimizeButton.Left+center.X,minimizeButton.Top+center.Y);
                    if (windowControlProbe.WindowTitleBar.GetChildAtPoint(titleBarPoint) != minimizeButton)
                        Environment.Exit(127);
                    minimizeButton.PerformClick();
                    if (windowControlProbe.WindowState != FormWindowState.Minimized || !IsIconic(windowControlProbe.Handle) ||
                        windowControlProbe.SidebarFrame.Padding != maximizedInset) Environment.Exit(62);
                    const int systemCommand = 0x0112, restoreCommand = 0xF120;
                    SendMessage(windowControlProbe.Handle,systemCommand,new IntPtr(restoreCommand),IntPtr.Zero);
                    Application.DoEvents();
                    var restoreDeadline = DateTime.UtcNow.AddSeconds(2);
                    while ((windowControlProbe.WindowState != FormWindowState.Maximized || IsIconic(windowControlProbe.Handle)) && DateTime.UtcNow < restoreDeadline) {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(20);
                    }
                    if (windowControlProbe.WindowState != FormWindowState.Maximized || IsIconic(windowControlProbe.Handle))
                        Environment.Exit(128);
                    windowControlProbe.ToggleMaximize();
                    if (windowControlProbe.WindowState != FormWindowState.Normal ||
                        windowControlProbe.MaximizeWindowButton.Text != "\uE922" ||
                        windowControlProbe.WindowTitleBar.Height != 42 || windowControlProbe.SidebarFrame.Padding.Left != 14) Environment.Exit(56);
                }
                probe.ClientSize = new Size(840,720);
                Application.DoEvents();
                var featuredTitle = tacticalBanner.Controls.OfType<PictureBox>().Single(logo => logo.AccessibleName == "Black Ops Cold War");
                if (tacticalBanner.Height != 380 || heroAction.Right != tacticalBanner.Width - 32 ||
                    featuredTitle.Right >= tacticalBanner.Width || heroAction.Left < 0) Environment.Exit(45);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Home-narrow.png"));
                }
                probe.ClientSize = new Size(1920,1000);
                probe.Data.SidebarMode = "Expanded";
                probe.Data.InterfaceTheme = "Navy Gradient";
                probe.ShowPage();
                if (probe.SidebarCredit.Text != "Designed By Nexaryse" ||
                    probe.SidebarCredit.Bottom + 1 != probe.NavigationButtons["Settings"].Parent.Top)
                    Environment.Exit(131);
                var chrome = probe.Sidebar;
                if (probe.NavigationButtons.ContainsKey("Lobbies") || probe.NavigationButtons.ContainsKey("Friends") ||
                    !probe.NavigationButtons.ContainsKey("Discord")) Environment.Exit(10);
                foreach (int width in new [] {840,1280,1920}) {
                    probe.ClientSize = new Size(width,720);
                    for (int attempt = 0; attempt < 4; attempt++) {
                        foreach (string destination in new [] {"Mods","Library","Servers","Settings","Launch"}) {
                            probe.NavigationButtons[destination].PerformClick();
                            var current = probe.Body;
                            probe.NavigationButtons[destination].PerformClick();
                            Application.DoEvents();
                            if (!ReferenceEquals(probe.Body,current) || !ReferenceEquals(probe.Sidebar,chrome) ||
                                probe.RenderedPage != destination || current.Width <= 0 || probe.Pages.Height <= 0 ||
                                probe.SidebarFrame.Width != 246 ||
                                probe.NavigationButtons["Launch"].IconOnly ||
                                !probe.Visible || !current.Visible) Environment.Exit(4);
                        }
                    }
                }
                var homeBeforeResize = probe.Body;
                probe.ClientSize = new Size(840,670);
                Application.DoEvents();
                if (probe.SidebarFrame.Width != 246 || !probe.SidebarName.Visible || probe.TitleWordmark.Text != "PERSEUS" || !ReferenceEquals(homeBeforeResize,probe.Body)) Environment.Exit(13);
                probe.Page = "Friends";
                probe.ShowPage();
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Friends-narrow.png"));
                }
                var friendsBeforeResize = probe.Body;
                probe.ClientSize = new Size(1280,670);
                Application.DoEvents();
                if (probe.SidebarFrame.Width != 246 || !ReferenceEquals(friendsBeforeResize,probe.Body) ||
                    !probe.SidebarName.Visible || probe.SidebarName.Text != "PERSEUS" || probe.TitleWordmark.Text != "PERSEUS") Environment.Exit(14);
                probe.Data.InterfaceTheme = "Tactical Black Ops";
                probe.Page = "Settings";
                probe.ShowPage();
                if (!probe.SidebarName.Visible || probe.SidebarFrame.Width != 254 || probe.WindowTitleBar.Height != 42) Environment.Exit(15);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Perseus-Settings.png"));
                }
                string previousLanguage = probe.Data.Language;
                probe.Data.Language = "English";
                probe.ShowPage();
                if (probe.NavigationButtons["Settings"].Font.FontFamily.Name != "Rajdhani") Environment.Exit(42);
                var tacticalPlayer = probe.Pages.Controls.OfType<SettingsSurface>().First();
                Point tacticalOrigin = probe.PointToClient(tacticalPlayer.PointToScreen(Point.Empty));
                if (tacticalOrigin != new Point(304,171) || tacticalPlayer.Height != 246 ||
                    tacticalPlayer.Controls.OfType<SettingsTile>().First().Left != 25 ||
                    ((LauncherButton)probe.DiscordSettingsAction).UppercaseLabel == false || probe.DiscordSettingsAction.Text != "Link")
                    Environment.Exit(74);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    var prefix = tacticalPlayer.Controls.OfType<Label>().First();
                    Point prefixOrigin = probe.PointToClient(prefix.PointToScreen(Point.Empty));
                    bool hasAmber = false;
                    for (int y = prefixOrigin.Y; y < prefixOrigin.Y + prefix.Height; y++) {
                        for (int x = prefixOrigin.X; x < prefixOrigin.X + prefix.Padding.Left; x++) {
                            Color pixel = shot.GetPixel(x,y);
                            if (pixel.R > 170 && pixel.G > 80 && pixel.B < 90) hasAmber = true;
                        }
                    }
                    if (!hasAmber || prefix.Text.StartsWith("//")) Environment.Exit(83);
                    shot.Save(Path.Combine(Folder,"Tactical-Rajdhani.png"));
                }
                probe.Body.ScrollTo(probe.Body.ScrollRange);
                var tacticalMaintenance = probe.Pages.Controls.OfType<SettingsSurface>()
                    .Single(section => Equals(section.Tag,"Maintenance"));
                int belowMaintenance = probe.ClientSize.Height - probe.PointToClient(
                    tacticalMaintenance.PointToScreen(new Point(0,tacticalMaintenance.Height))).Y;
                if (Math.Abs(belowMaintenance - 145) > 1) Environment.Exit(101);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Tactical-maintenance.png"));
                }
                probe.Body.ScrollTo(0);
                probe.Data.Language = previousLanguage;
                foreach (string theme in new [] {"Dark","Navy Dark","Tactical Modern Warfare"}) {
                    probe.Data.InterfaceTheme = theme;
                    probe.ShowPage();
                    using (var shot = new Bitmap(probe.Width,probe.Height)) {
                        probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                        shot.Save(Path.Combine(Folder,theme + ".png"));
                    }
                }
                if (!probe.Tactical || probe.Accent != Color.FromArgb(164,210,51)) Environment.Exit(16);
                probe.Page = "Settings";
                probe.ShowPage();
                probe.NavigationButtons["Servers"].PerformClick();
                if (probe.RenderedPage != "Servers") Environment.Exit(17);
                probe.Page = "Settings";
                probe.ShowPage();
                LauncherButton languageField = null;
                foreach (Control section in probe.Pages.Controls)
                    foreach (Control row in section.Controls)
                        foreach (Control field in row.Controls)
                            if (field is LauncherButton && field.AccessibleName == "Язык, Русский") languageField = (LauncherButton)field;
                if (languageField == null || languageField.ContextMenuStrip.Width != languageField.Width ||
                    languageField.ContextMenuStrip.Size != new Size(200,76) ||
                    !((ToolStripMenuItem)languageField.ContextMenuStrip.Items[3]).Checked ||
                    languageField.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(item => item.Height != 18)) Environment.Exit(18);
                languageField.ContextMenuStrip.PerformLayout();
                if (languageField.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(item =>
                    item.Placement != ToolStripItemPlacement.Main || item.Bounds.Bottom > languageField.ContextMenuStrip.Height))
                    Environment.Exit(80);
                using (var shot = new Bitmap(languageField.ContextMenuStrip.Width,languageField.ContextMenuStrip.Height)) {
                    languageField.ContextMenuStrip.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Language-menu.png"));
                }
                languageField.ContextMenuStrip.Items[0].PerformClick();
                if (probe.Data.Language != "English") Environment.Exit(19);
                probe.Data.OfflineMode = true;
                bool onlineButtonClicked = false;
                using (var button = probe.NetworkAction("Link Discord",delegate { onlineButtonClicked = true; })) {
                    button.PerformClick();
                    if (button.Enabled || onlineButtonClicked) Environment.Exit(20);
                }
                if (!probe.Save()) Environment.Exit(21);
                using (var offlineReload = new Launcher()) if (!offlineReload.Offline) Environment.Exit(22);
                probe.Data.SidebarMode = "Automatic";
                probe.ShowPage();
                var stablePage = probe.Body;
                foreach (int width in new[] { 840,1280,840,1280 }) {
                    probe.ClientSize = new Size(width,670);
                    Application.DoEvents();
                    if (probe.SidebarFrame.Width != probe.SidebarWidth(false) || !probe.SidebarName.Visible ||
                        !ReferenceEquals(stablePage,probe.Body)) Environment.Exit(23);
                }
                probe.Data.SidebarMode = "Compact";
                probe.ShowPage();
                if (probe.SidebarFrame.Width != probe.SidebarWidth(true) || probe.SidebarName.Visible)
                    Environment.Exit(26);
                probe.Data.SidebarMode = "Expanded";
                probe.ShowPage();
                if (!probe.HelpShortcut.Visible || !probe.HelpShortcut.IconOnly) Environment.Exit(29);
                probe.HelpShortcut.PerformClick();
                if (probe.RenderedPage != "Help") Environment.Exit(30);
                using (var shot = new Bitmap(probe.Width,probe.Height)) {
                    probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                    shot.Save(Path.Combine(Folder,"Support.png"));
                }
                probe.BeginInvoke((Action)delegate {
                    foreach (Form dialog in probe.OwnedForms) {
                        if (dialog.Text != "Reset preferences") continue;
                        using (var screenshot = new Bitmap(dialog.Width,dialog.Height)) {
                            dialog.DrawToBitmap(screenshot,new Rectangle(Point.Empty,screenshot.Size));
                            screenshot.Save(Path.Combine(Folder,"ResetDialog.png"));
                        }
                        ((Button)dialog.CancelButton).PerformClick();
                        return;
                    }
                    Environment.Exit(31);
                });
                if (probe.ShowSettingsDialog("Reset preferences","Test confirmation",true)) Environment.Exit(32);
                string fakeSteam = Path.Combine(Folder,"steam");
                string fakeApps = Path.Combine(fakeSteam,"steamapps");
                string fakeGame = Path.Combine(fakeApps,"common","Cold War");
                Directory.CreateDirectory(fakeGame);
                string manifest = Path.Combine(fakeApps,"appmanifest_" + SteamAppId + ".acf");
                File.WriteAllText(manifest,"\"StateFlags\" \"2\"\n\"installdir\" \"Cold War\"");
                File.AppendAllText(manifest, "\n\"BytesToDownload\" \"100\"\n\"BytesDownloaded\" \"30\"");
                var pendingInstall = ReadSteamInstallation(fakeSteam);
                if (pendingInstall == null || pendingInstall.Folder != null ||
                    pendingInstall.Downloaded != 30 || pendingInstall.Total != 100) Environment.Exit(33);
                probe.Page = "Install";
                probe.ShowPage();
                probe.Data.OfflineMode = false;
                File.WriteAllText(manifest,"\"StateFlags\" \"4\"\n\"installdir\" \"Cold War\"");
                if (FindSteamInstall(fakeSteam) != null) Environment.Exit(84);
                string steamGameExe = Path.Combine(fakeGame,SteamGameExecutable);
                File.WriteAllBytes(steamGameExe,new byte[0]);
                if (!IsSteamGameExecutable(steamGameExe,fakeGame) ||
                    IsSteamGameExecutable(Path.Combine(fakeGame,"Other.exe"),fakeGame) ||
                    IsSteamGameExecutable(Path.Combine(fakeApps,SteamGameExecutable),fakeGame))
                    Environment.Exit(85);
                if (FindSteamInstall(fakeSteam) != fakeGame) Environment.Exit(34);
                using (var picker = probe.CreateGamePicker(fakeGame)) {
                    if (picker.InitialDirectory != fakeGame || picker.FileName != SteamGameExecutable ||
                        !picker.CheckFileExists || !picker.RestoreDirectory) Environment.Exit(88);
                }
                probe.LinkLocalGame(steamGameExe,fakeGame);
                if (!probe.Data.UseSteamInstall || probe.Data.Target != steamGameExe) Environment.Exit(86);
                probe.SteamInstallFolder = null;
                probe.RefreshGameLinkText();
                if (probe.GameLinkText.Text != probe.T("The linked game installation is unavailable.")) Environment.Exit(90);
                probe.SteamInstallFolder = fakeGame;
                probe.RefreshGameLinkText();
                if (probe.GameLinkText.Text != probe.T("Game installation linked")) Environment.Exit(91);
                using (var steamReload = new Launcher())
                    if (!steamReload.Data.UseSteamInstall || steamReload.Data.Target != steamGameExe) Environment.Exit(87);
                if (String.IsNullOrWhiteSpace(DiscordApplicationId())) Environment.Exit(35);
                probe.Data.OfflineMode = false;
                probe.Page = "Settings";
                probe.ShowPage();
                if (probe.DiscordStatus.Text != "Not linked" || probe.DiscordSettingsAction.Text != "Link") Environment.Exit(36);
                using (probe.DiscordPending = new CancellationTokenSource()) {
                    probe.RefreshDiscordLink();
                    Application.DoEvents();
                    var accountActions = probe.DiscordSettingsAction.Parent;
                    if (accountActions.Right > accountActions.Parent.ClientSize.Width - 10 ||
                        probe.DiscordSettingsAction.Right > accountActions.ClientSize.Width) Environment.Exit(57);
                }
                probe.DiscordPending = null;
                probe.RefreshDiscordLink();
                probe.BeginInvoke((Action)delegate {
                    foreach (Form dialog in probe.OwnedForms) {
                        if (dialog.Text != "Link Discord") continue;
                        using (var screenshot = new Bitmap(dialog.Width,dialog.Height)) {
                            dialog.DrawToBitmap(screenshot,new Rectangle(Point.Empty,screenshot.Size));
                            screenshot.Save(Path.Combine(Folder,"Discord-link.png"));
                        }
                        ((Button)dialog.CancelButton).PerformClick();
                        return;
                    }
                    Environment.Exit(37);
                });
                probe.DiscordSettingsAction.PerformClick();
                if (probe.DiscordPending != null) Environment.Exit(38);
                Task.Run(() => probe.VerifyDiscordCallback()).GetAwaiter().GetResult();
                string savedGate = Environment.GetEnvironmentVariable("PERSEUS_WWII_GATE_ORIGIN");
                string gateFixture = Path.Combine(Folder,"wwii-gate-url.txt");
                try {
                    Environment.SetEnvironmentVariable("PERSEUS_WWII_GATE_ORIGIN",null);
                    if (Task.Run(() => probe.AuthorizeWorldWarII()).GetAwaiter().GetResult() != null)
                        throw new InvalidDataException("WWII gate was enabled without configuration.");
                    File.WriteAllText(gateFixture,"http://gate.invalid/");
                    bool rejectedGate = false;
                    try { Task.Run(() => probe.AuthorizeWorldWarII()).GetAwaiter().GetResult(); }
                    catch (InvalidOperationException) { rejectedGate = true; }
                    if (!rejectedGate) throw new InvalidDataException("WWII accepted an insecure gate.");
                } finally {
                    if (File.Exists(gateFixture)) File.Delete(gateFixture);
                    Environment.SetEnvironmentVariable("PERSEUS_WWII_GATE_ORIGIN",savedGate);
                }
                string originalFolder = Folder, originalState = State;
                try {
                    Folder = Path.Combine(originalFolder,"other-windows-profile");
                    State = Path.Combine(Folder,"launcher.xml");
                    using (var otherProfile = new Launcher()) {
                        if (!String.IsNullOrEmpty(otherProfile.Data.DiscordUserId)) Environment.Exit(63);
                        otherProfile.SaveDiscordProfile("123456789012345678","fixture-user",DiscordApplicationId());
                    }
                    using (var reopened = new Launcher()) {
                        if (reopened.Data.DiscordUserId != "123456789012345678" ||
                            reopened.Data.DiscordUsername != "fixture-user") Environment.Exit(64);
                    }
                } finally {
                    Folder = originalFolder;
                    State = originalState;
                }
                using (var originalProfile = new Launcher()) {
                    if (!String.IsNullOrEmpty(originalProfile.Data.DiscordUserId)) Environment.Exit(65);
                }
                if (args.Length >= 3) {
                    string testTarget = Path.GetFullPath(args[2]);
                    string marker = Path.Combine(Path.GetDirectoryName(testTarget),"launch-verified.txt");
                    probe.Data.MinimizeOnPlay = false;
                    probe.Data.CloseOnPlay = false;
                    probe.Page = "Launch";
                    probe.LinkLocalGame(testTarget);
                    using (var picker = probe.CreateGamePicker(null)) {
                        if (picker.InitialDirectory != Path.GetDirectoryName(testTarget) ||
                            picker.FileName != Path.GetFileName(testTarget)) Environment.Exit(89);
                    }
                    using (var shot = new Bitmap(probe.Width,probe.Height)) {
                        probe.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                        shot.Save(Path.Combine(Folder,"Home-linked.png"));
                    }
                    LauncherButton play = null;
                    foreach (Control control in probe.Pages.Controls)
                        foreach (Control child in control.Controls)
                            if (child is LauncherButton && child.Text == probe.T("Play")) play = (LauncherButton)child;
                    if (play == null) Environment.Exit(27);
                    if (probe.HomeAction.Text != probe.T("Play")) Environment.Exit(82);
                    if (File.Exists(marker)) File.Delete(marker);
                    int formsBeforePlay = Application.OpenForms.Count;
                    probe.HomeAction.PerformClick();
                    for (int attempt=0; attempt<30 && !File.Exists(marker); attempt++) System.Threading.Thread.Sleep(50);
                    if (!File.Exists(marker) || Application.OpenForms.Count != formsBeforePlay) Environment.Exit(105);
                    probe.OpenGamePage(LauncherCatalog.Last());
                    if (probe.RenderedPage != "Game" || !probe.Pages.Controls.OfType<WallpaperPanel>().Any()) Environment.Exit(116);
                    probe.Play();
                    for (int attempt=0; attempt<30 && !File.Exists(marker); attempt++) System.Threading.Thread.Sleep(50);
                    if (!File.Exists(marker) || String.IsNullOrEmpty(probe.Data.LastPlayed) ||
                        !File.ReadAllText(LogPath).Contains(Path.GetFileName(testTarget))) Environment.Exit(28);
                }


                probe.Page = "Servers";
                probe.ServerGame = null;
                probe.ShowPage();
                foreach (Control control in probe.Pages.Controls.Cast<Control>().ToArray()) control.Dispose();
                foreach(var id in new[] {"bf3","bf4","bf1","bfv","xdefiant","swbf2","mw2019","tf2","halo2","bfbc2"}) {
                    var entry=LauncherCatalog.Single(game=>game.Id==id);
                    if(!HasServerList(entry) || !UsesClientServerBrowser(entry)) Environment.Exit(122);
                    probe.ShowServerList(entry,new List<ListedServer> {new ListedServer {Address="public-fixture",Name="Public browser fixture",Map="Map",Mode="Mode",Region="EU",Players=3,Capacity=64,Ping=-1}});
                    var clientTable=probe.Pages.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<DataGridView>()).Single();
                    if(clientTable.Rows.Count!=1 || clientTable.Rows[0].Cells[1].Value.ToString()!="Public browser fixture") Environment.Exit(126);
                    foreach(Control control in probe.Pages.Controls.Cast<Control>().ToArray()) control.Dispose();
                }
                foreach(var id in new[] {"bf3","bf4","bf1","bfv","swbf2"}) {
                    probe.ModGame=LauncherCatalog.Single(game=>game.Id==id);
                    if(!CatalogModGames.Contains(id)) Environment.Exit(124);
                    probe.ShowMods();
                    if(!probe.Pages.Controls.Cast<Control>().Any(control=>Equals(control.Tag,"Client mods"))) Environment.Exit(125);
                    foreach(Control control in probe.Pages.Controls.Cast<Control>().ToArray()) control.Dispose();
                }
                probe.ModGame=null;
                var serverFixture = ReadServerList("{\"servers\":[{\"id\":\"203.0.113.5:28960\",\"name\":\"Featured fixture\",\"mode\":\"mp\",\"players\":2,\"maxPlayers\":16,\"tag\":{\"featured\":0,\"type\":\"official\"}},{\"id\":\"203.0.113.6:28960\",\"name\":\"Other fixture\",\"mode\":\"zm\",\"players\":1,\"maxPlayers\":8}]}");
                string copiedCommand = null;
                probe.ShowServerList(LauncherCatalog.Single(entry => entry.Id == "bo2"),serverFixture,
                    command => copiedCommand = command);
                var serverTable = probe.Pages.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<DataGridView>()).Single();
                if (serverTable.Rows.Count != 3 || serverTable.ColumnCount != 9 ||
                    (string)serverTable.Rows[1].Cells[8].Value != probe.T("Copy").ToUpperInvariant() ||
                    serverTable.Columns.Cast<DataGridViewColumn>().Skip(4).Take(3).Any(column =>
                        !column.Visible || column.Width < TextRenderer.MeasureText(column.HeaderText,NavFont).Width+24))
                    Environment.Exit(118);
                probe.Fit();
                var copyCell = serverTable.GetCellDisplayRectangle(8,1,true);
                if (copyCell.Width == 0) Environment.Exit(124);
                var clickPoint = new IntPtr((copyCell.Left+copyCell.Width/2) | ((copyCell.Top+copyCell.Height/2)<<16));
                SendMessage(serverTable.Handle,0x0201,new IntPtr(1),clickPoint);
                SendMessage(serverTable.Handle,0x0202,IntPtr.Zero,clickPoint);
                if (copiedCommand != "connect 203.0.113.5:28960") Environment.Exit(125);
                using (var preview = new Bitmap(serverTable.Width,serverTable.Height))
                    serverTable.DrawToBitmap(preview,new Rectangle(Point.Empty,preview.Size));
                probe.Page = "Mods";
                probe.ShowPage();
                if (!probe.Pages.Controls.OfType<Panel>().Any(panel => panel.Controls.OfType<WallpaperPanel>().Any()))
                    Environment.Exit(119);

                probe.Data.InterfaceTheme = "Navy Gradient";
                probe.Data.Language = "English";
                var hubGame = LauncherCatalog.Single(entry => entry.Id == "cod4");
                foreach (string hub in new[] {"Mods","Servers"}) {
                    probe.Page = hub;
                    probe.ModGame = hubGame;
                    probe.ModTab = 1;
                    probe.ServerGame = hub == "Servers" ? hubGame : null;
                    probe.ShowPage();
                    var hubHero = probe.Pages.Controls.OfType<WallpaperPanel>().Single();
                    var pageButton = hubHero.Controls.OfType<LauncherButton>().Single(button => button.Text == probe.T("Game page"));
                    var setupButton = hubHero.Controls.OfType<LauncherButton>().Single(button => button.Text == probe.T("Setup"));
                    if (!pageButton.Enabled || pageButton.Right >= setupButton.Left ||
                        new[] {pageButton,setupButton}.Any(button => TextRenderer.MeasureText(button.Text.ToUpperInvariant(),
                            button.Font).Width > button.Width-3-2*button.LabelInset.Value)) Environment.Exit(121);
                    using (var shot = new Bitmap(hubHero.Width,hubHero.Height)) {
                        hubHero.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                        shot.Save(Path.Combine(Folder,hub+"-header.png"));
                    }
                    if (hub == "Servers") {
                        var results = probe.Pages.Controls.OfType<Panel>().Single(panel => Equals(panel.Tag,"Server results"));
                        var toolbar = results.Controls.OfType<Panel>().Single(panel => panel.Controls.OfType<FlowLayoutPanel>().Any());
                        var filters = toolbar.Controls.OfType<FlowLayoutPanel>().First();
                        foreach (string label in new[] {"Favorites","Hide empty","Hide full"}) {
                            var filter = filters.Controls.OfType<LauncherButton>().Single(button => button.Text == probe.T(label));
                            if (filter.Right > filters.ClientSize.Width ||
                                TextRenderer.MeasureText(filter.Text.ToUpperInvariant(),filter.Font).Width >
                                    filter.Width-3-2*filter.LabelInset.Value) Environment.Exit(123);
                        }
                        using (var shot = new Bitmap(toolbar.Width,toolbar.Height)) {
                            toolbar.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                            shot.Save(Path.Combine(Folder,"Servers-toolbar.png"));
                        }
                    }
                    pageButton.PerformClick();
                    if (probe.RenderedPage != "Game" || probe.DetailGame != hubGame) Environment.Exit(122);
                }

                Func<string> installPath;
                Func<string[]> installSelection;
                probe.Data.InterfaceTheme = "Tactical Black Ops";
                using (var dialog = probe.CreateInstallOptions(LauncherCatalog.Single(entry => entry.Id == "waw"),
                    out installPath,out installSelection)) {
                    if (!installSelection().Contains("base") || installPath().Length != 0 ||
                        ((Button)dialog.AcceptButton).Enabled) Environment.Exit(117);
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.Location = new Point(-20000,-20000);
                    dialog.Show(probe);
                    Application.DoEvents();
                    using (var shot = new Bitmap(dialog.Width,dialog.Height)) {
                        dialog.DrawToBitmap(shot,new Rectangle(Point.Empty,shot.Size));
                        shot.Save(Path.Combine(Folder,"Download-options.png"));
                    }
                }

            }
            return;
        }
        if (HasFlag(args,"--portable") || HasFlag(args,"-portable")) {
            Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Project Vostok Data");
            State = Path.Combine(Folder,"launcher.xml");
        }
        BattleCatInstaller.RefreshExistingServers();
        using (var app = new Launcher(HasFlag(args,"--offline") || HasFlag(args,"-offline"))) {
            foreach (string arg in args) {
                switch (arg.ToLowerInvariant()) {
                    case "--home": app.Page = "Launch"; break;
                    case "--library": app.Page = "Library"; break;
                    case "--friends": app.Page = "Launch"; break;
                    case "--servers": app.Page = "Servers"; break;
                    case "--mods": app.Page = "Mods"; break;
                    case "--install": app.Page = "Install"; break;
                    case "--settings": app.Page = "Settings"; break;
                }
            }
            app.ShowPage();
            app.Load += delegate { app.PlaceStartupWindow(); };
            app.Shown += async delegate { await FinishLauncherUpdate(); app.CheckGitHubUpdate(false); app.RefreshDiscordPresence(); };
            app.FormClosed += delegate { app.StopDiscordPresence(); };
            Application.Run(app);
        }
    }
    void PlaceStartupWindow() {
        if (WindowState != FormWindowState.Normal) return;
        var monitor = Screen.FromPoint(Cursor.Position);
        Bounds = CenteredWindowBounds(monitor.WorkingArea,Size);
        MaximizedBounds = new Rectangle(Point.Empty,monitor.Bounds.Size);
        WindowState = FormWindowState.Maximized;
    }
    static Rectangle CenteredWindowBounds(Rectangle workingArea,Size preferred) {
        int width = Math.Min(workingArea.Width,preferred.Width);
        int height = Math.Min(workingArea.Height,preferred.Height);
        return new Rectangle(workingArea.Left+(workingArea.Width-width)/2,
            workingArea.Top+(workingArea.Height-height)/2,width,height);
    }
    static bool HasFlag(string[] args,string flag) {
        return Array.Exists(args,value => String.Equals(flag,value,StringComparison.OrdinalIgnoreCase));
    }
    Launcher(bool offlineSession = false) {
        OfflineSession = offlineSession;
        Text = "PERSEUS";
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(1280,800);
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        MinimumSize = new Size(810,575);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        BackColor = Base;
        ForeColor = Ink;
        try { if (File.Exists(State)) using (var file = File.OpenRead(State)) Data = (LauncherData)Serializer.Deserialize(file); }
        catch (Exception ex) { StartupError = ex.Message; }
        ShowPage();
    }
    bool Save() {
        try {
            Directory.CreateDirectory(Folder);
            string temp = State + ".tmp";
            using (var file = File.Create(temp)) Serializer.Serialize(file, Data);
            if (File.Exists(State)) File.Replace(temp, State, null); else File.Move(temp, State);
            return true;
        } catch (Exception ex) { Error("Could not save your changes.", ex); return false; }
    }
    void Error(string message, Exception ex) {
        MessageBox.Show(this, T(message) + (ex == null ? "" : "\n\n" + ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
    static readonly Dictionary<string,string[]> Translations = new Dictionary<string,string[]> {
        { "Could not read saved preferences.", new [] {"No se pudieron leer las preferencias guardadas.", "Impossible de lire les préférences enregistrées.", "Не удалось прочитать сохранённые настройки."} },
        { "Could not save your changes.", new [] {"No se pudieron guardar los cambios.", "Impossible d’enregistrer les modifications.", "Не удалось сохранить изменения."} },
        { "Choose your Cold War shortcut or executable", new [] {"Elige el acceso directo o ejecutable de Cold War", "Choisissez le raccourci ou l’exécutable de Cold War", "Выберите ярлык или исполняемый файл Cold War"} },
        { "Game shortcuts and executables", new [] {"Accesos directos y ejecutables de juegos", "Raccourcis et exécutables de jeu", "Ярлыки и исполняемые файлы игр"} },
        { "The selected shortcut or executable has moved.", new [] {"El acceso directo o ejecutable seleccionado ha cambiado de ubicación.", "Le raccourci ou l’exécutable sélectionné a été déplacé.", "Выбранный ярлык или исполняемый файл перемещён."} },
        { "Could not start Cold War.", new [] {"No se pudo iniciar Cold War.", "Impossible de lancer Cold War.", "Не удалось запустить Cold War."} },
        { "Use a Discord application configured as a public OAuth client.", new [] {"Usa una aplicación de Discord configurada como cliente OAuth público.", "Utilisez une application Discord configurée en client OAuth public.", "Используйте приложение Discord, настроенное как публичный клиент OAuth."} },
        { "Enter a valid Discord application ID.", new [] {"Introduce un ID de aplicación de Discord válido.", "Saisissez un ID d’application Discord valide.", "Введите действительный ID приложения Discord."} },
        { "Discord authorization timed out.", new [] {"Se agotó el tiempo de autorización de Discord.", "Le délai d’autorisation Discord a expiré.", "Время ожидания авторизации Discord истекло."} },
        { "Return to the Cold War launcher.", new [] {"Vuelve al iniciador de Cold War.", "Revenez au lanceur Cold War.", "Вернитесь в лаунчер Cold War."} },
        { "Invalid authorization request.", new [] {"Solicitud de autorización no válida.", "Demande d’autorisation non valide.", "Недействительный запрос авторизации."} },
        { "Add a flag after the executable path in a Windows shortcut.", new [] {"Añade un parámetro después de la ruta del ejecutable en un acceso directo de Windows.", "Ajoutez une option après le chemin de l’exécutable dans un raccourci Windows.", "Добавьте параметр после пути к исполняемому файлу в ярлыке Windows."} },
        { "Reset the display name, appearance, and launcher behavior? Your game shortcut and contacts will be kept.", new [] {"¿Restablecer el nombre, la apariencia y el comportamiento? Se conservarán el acceso directo y los contactos.", "Réinitialiser le nom, l’apparence et le comportement ? Votre raccourci de jeu et vos contacts seront conservés.", "Сбросить имя, оформление и поведение лаунчера? Ярлык игры и контакты будут сохранены."} },
        { "Could not write to the launch log.", new [] {"No se pudo escribir en el registro de inicio.", "Impossible d’écrire dans le journal de lancement.", "Не удалось записать данные в журнал запуска."} },
        { "Launcher console", new [] {"Consola del iniciador", "Console du lanceur", "Консоль лаунчера"} },
        { "No launch activity recorded yet.", new [] {"Aún no hay actividad de inicio registrada.", "Aucune activité de lancement enregistrée.", "Запуски пока не зарегистрированы."} },
        { "Could not read the launch log.", new [] {"No se pudo leer el registro de inicio.", "Impossible de lire le journal de lancement.", "Не удалось прочитать журнал запуска."} },
        { "Could not open the log folder.", new [] {"No se pudo abrir la carpeta de registros.", "Impossible d’ouvrir le dossier des journaux.", "Не удалось открыть папку журналов."} },
        { "Play with friends", new [] {"Juega con amigos", "Jouez avec vos amis", "Играйте с друзьями"} },
        { "Player profile", new [] {"Perfil del jugador", "Profil du joueur", "Профиль игрока"} },
        { "Share your tag so friends can save it.", new [] {"Comparte tu etiqueta con tus amigos.", "Partagez votre identifiant avec vos amis.", "Поделитесь тегом с друзьями."} },
        { "Connect your Discord account.", new [] {"Conecta tu cuenta de Discord.", "Connectez votre compte Discord.", "Подключите аккаунт Discord."} },
        { "Play", new [] {"Jugar","Jouer","Играть"} },
        { "Link game EXE", new [] {"Vincular ejecutable","Associer l’exécutable","Указать EXE игры"} },
        { "Minimize window", new [] {"Minimizar ventana","Réduire la fenêtre","Свернуть окно"} },
        { "Maximize window", new [] {"Maximizar ventana","Agrandir la fenêtre","Развернуть окно"} },
        { "Restore window", new [] {"Restaurar ventana","Restaurer la fenêtre","Восстановить окно"} },
        { "Close window", new [] {"Cerrar ventana","Fermer la fenêtre","Закрыть окно"} },
        { "Display name", new [] {"Nombre visible","Nom d’affichage","Отображаемое имя"} },
        { "Player avatar", new [] {"Avatar del jugador","Avatar du joueur","Аватар игрока"} },
        { "Vertical scroll position", new [] {"Posición de desplazamiento vertical","Position du défilement vertical","Положение вертикальной прокрутки"} },
        { "Link", new [] {"Vincular","Associer","Подключить"} },
        { "Not linked", new [] {"Sin vincular","Non associé","Не подключён"} },
        { "Waiting for authorization", new [] {"Esperando autorización","Autorisation en attente","Ожидание авторизации"} },
        { "Continue to Discord to approve linking with PERSEUS.", new [] {"Continúa en Discord para aprobar la vinculación con PERSEUS.","Continuez sur Discord pour autoriser l’association à PERSEUS.","Перейдите в Discord и подтвердите подключение к PERSEUS."} },
        { "Continue with Discord", new [] {"Continuar con Discord","Continuer avec Discord","Продолжить с Discord"} },
        { "Link Discord", new [] {"Vincular Discord", "Associer Discord", "Подключить Discord"} },
        { "Unlink", new [] {"Desvincular", "Dissocier", "Отключить"} },
        { "Discord application", new [] {"Aplicación de Discord", "Application Discord", "Приложение Discord"} },
        { "Registered redirect URL", new [] {"URL de redirección registrada", "URL de redirection enregistrée", "Зарегистрированный URL перенаправления"} },
        { "Discord application ID", new [] {"ID de aplicación de Discord", "ID de l’application Discord", "ID приложения Discord"} },
        { "Continue", new [] {"Continuar", "Continuer", "Продолжить"} },
        { "Could not link Discord.", new [] {"No se pudo vincular Discord.", "Impossible d’associer Discord.", "Не удалось подключить Discord."} },
        { "Friend tag", new [] {"Etiqueta de amigo","Identifiant d’un ami","Тег друга"} },
        { "Add friend", new [] {"Añadir amigo","Ajouter un ami","Добавить друга"} },
        { "Add a friend by their six-digit launcher tag.", new [] {"Añade a un amigo con su etiqueta de seis cifras.","Ajoutez un ami avec son identifiant à six chiffres.","Добавьте друга по шестизначному тегу лаунчера."} },
        { "Enter # followed by six digits.", new [] {"Escribe # seguido de seis cifras.","Saisissez # suivi de six chiffres.","Введите # и шесть цифр."} },
        { "This friend is already saved.", new [] {"Ya has guardado a este amigo.","Cet ami est déjà enregistré.","Этот друг уже сохранён."} },
        { "Open log folder", new [] {"Abrir carpeta de registros","Ouvrir le dossier des journaux","Открыть папку журналов"} },
        { "Launcher tools", new [] {"Herramientas","Outils du lanceur","Инструменты лаунчера"} },
        { "View logs or restore preferences.", new [] {"Consulta registros o restablece preferencias.","Consultez les journaux ou réinitialisez les préférences.","Просмотрите журналы или сбросьте настройки."} },
        { "Home", new [] {"Inicio", "Accueil", "Главная"} },
        { "Could not open the game client.", new [] {"No se pudo abrir el cliente del juego.","Impossible d’ouvrir le client du jeu.","Не удалось открыть игровой клиент."} },
        { "Ready to play", new [] {"Listos para jugar","Prêts à jouer","Готовые к запуску"} },
        { "All", new [] {"Todos","Tous","Все"} },
        { "Installed", new [] {"Instalados","Installés","Установленные"} },
        { "Not installed", new [] {"Sin instalar","Non installés","Не установлены"} },
        { "Servers", new [] {"Servidores","Serveurs","Серверы"} },
        { "Mods", new [] {"Mods","Mods","Моды"} },
        { "Download info", new [] {"Información de descarga","Infos de téléchargement","Данные загрузки"} },
        { "To download", new [] {"Por descargar","À télécharger","К загрузке"} },
        { "Manage Install", new [] {"Gestionar instalación","Gérer l’installation","Управление установкой"} },
        { "Required", new [] {"Obligatorio","Requis","Обязательно"} },
        { "Welcome to PERSEUS", new [] {"Te damos la bienvenida a PERSEUS","Bienvenue dans PERSEUS","Добро пожаловать в PERSEUS"} },
        { "Open the Library to install a game, link an existing copy, or play.", new [] {"Abre la Biblioteca para instalar, vincular o jugar a un título.","Ouvrez la bibliothèque pour installer un jeu, associer une copie existante ou jouer.","Откройте библиотеку, чтобы установить, подключить или запустить игру."} },
        { "COMING SOON", new [] {"PRÓXIMAMENTE","BIENTÔT","СКОРО"} },
        { "Link installed game", new [] {"Vincular juego instalado","Associer un jeu installé","Связать установленную игру"} },
        { "In public servers", new [] {"En servidores públicos","Sur les serveurs publics","На публичных серверах"} },
        { "In launcher", new [] {"En el iniciador","Dans le lanceur","В лаунчере"} },
        { "Games appear here after setup.", new [] {"Los juegos aparecen aquí después de configurarlos.","Les jeux apparaissent ici après leur configuration.","Здесь появятся настроенные игры."} },
        { "Campaign and Multiplayer", new [] {"Campaña y multijugador","Campagne et multijoueur","Кампания и сетевая игра"} },
        { "Select game mode", new [] {"Seleccionar modo de juego","Sélectionner un mode de jeu","Выбор режима игры"} },
        { "Singleplayer", new [] {"Un jugador","Solo","Одиночная игра"} },
        { "Remember this choice", new [] {"Recordar esta selección","Mémoriser ce choix","Запомнить выбор"} },
        { "Setup", new [] {"Configurar","Configurer","Настройка"} },
        { "I already have the game installed", new [] {"Ya tengo el juego instalado","Le jeu est déjà installé","Игра уже установлена"} },
        { "Download the game", new [] {"Descargar el juego","Télécharger le jeu","Скачать игру"} },
        { "Install location", new [] {"Ubicación de instalación","Dossier d’installation","Папка установки"} },
        { "Selected download size", new [] {"Tamaño de la descarga","Taille du téléchargement","Размер загрузки"} },
        { "Available space", new [] {"Espacio disponible","Espace disponible","Свободное место"} },
        { "Manage your profile and saved friends.", new [] {"Gestiona tu perfil y tus amigos guardados.","Gérez votre profil et vos amis enregistrés.","Управляйте профилем и сохранёнными друзьями."} },
        { "Create profile", new [] {"Crear perfil","Créer un profil","Создать профиль"} },
        { "Create your PERSEUS profile", new [] {"Crea tu perfil PERSEUS","Créez votre profil PERSEUS","Создайте профиль PERSEUS"} },
        { "Local profile", new [] {"Perfil local","Profil local","Локальный профиль"} },
        { "Recovery code", new [] {"Código de recuperación","Code de récupération","Код восстановления"} },
        { "Handle", new [] {"Alias","Identifiant","Псевдоним"} },
        { "About me", new [] {"Sobre mí","À propos de moi","О себе"} },
        { "Favourite game", new [] {"Juego favorito","Jeu préféré","Любимая игра"} },
        { "Profile colour", new [] {"Color del perfil","Couleur du profil","Цвет профиля"} },
        { "Installation complete", new [] {"Instalación completa","Installation terminée","Установка завершена"} },
        { "Installation paused", new [] {"Instalación pausada","Installation suspendue","Установка приостановлена"} },
        { "Installation failed", new [] {"Error de instalación","Échec de l’installation","Ошибка установки"} },
        { "Library", new [] {"Biblioteca","Bibliothèque","Библиотека"} },
        { "Manage", new [] {"Gestionar","Gérer","Управление"} },
        { "Campaign", new [] {"Campaña","Campagne","Кампания"} },
        { "Multiplayer", new [] {"Multijugador","Multijoueur","Сетевая игра"} },
        { "Zombies", new [] {"Zombis","Zombies","Зомби"} },
        { "Friends", new [] {"Amigos", "Amis", "Друзья"} },
        { "Install", new [] {"Instalar", "Installer", "Установка"} },
        { "Lobbies", new [] {"Salas", "Salons", "Лобби"} },
        { "Settings", new [] {"Ajustes", "Paramètres", "Настройки"} },
        { "Language", new [] {"Idioma", "Langue", "Язык"} },
        { "Choose the launcher interface language.", new [] {"Elige el idioma de la interfaz.", "Choisissez la langue de l’interface.", "Выберите язык интерфейса."} },
        { "Player", new [] {"Jugador", "Joueur", "Игрок"} },
        { "Support", new [] {"Ayuda","Assistance","Поддержка"} },
        { "Get help with Cold War setup and launcher troubleshooting.", new [] {"Obtén ayuda con la instalación de Cold War y el iniciador.","Obtenez de l’aide pour installer Cold War et dépanner le lanceur.","Помощь с установкой Cold War и устранением неполадок лаунчера."} },
        { "Cold War setup", new [] {"Configuración de Cold War","Configuration de Cold War","Настройка Cold War"} },
        { "Open Install", new [] {"Abrir instalación","Ouvrir l’installation","Открыть установку"} },
        { "Troubleshooting", new [] {"Solución de problemas","Dépannage","Устранение неполадок"} },
        { "The linked game installation is unavailable.", new [] {"La instalación vinculada no está disponible.","L’installation associée est indisponible.","Связанная установка игры недоступна."} },
        { "Game installation linked", new [] {"Instalación vinculada","Installation associée","Установка игры подключена"} },
        { "Check again", new [] {"Comprobar de nuevo","Vérifier à nouveau","Проверить снова"} },
        { "Game content", new [] {"Contenido del juego","Contenu du jeu","Компоненты игры"} },
        { "Campaign, Multiplayer, and Zombies", new [] {"Campaña, multijugador y zombis","Campagne, multijoueur et zombies","Кампания, сетевая игра и зомби"} },
        { "Open install guide", new [] {"Abrir guía de instalación","Ouvrir le guide d’installation","Открыть руководство"} },
        { "Game stores", new [] {"Tiendas de juegos","Boutiques de jeux","Магазины игр"} },
        { "Open store", new [] {"Abrir tienda","Ouvrir la boutique","Открыть магазин"} },
        { "Local installation", new [] {"Instalación local","Installation locale","Локальная установка"} },
        { "Featured", new [] {"Destacado","À la une","В центре внимания"} },
        { "Theme", new [] {"Tema","Thème","Тема"} },
        { "Choose the launcher’s panel and tile style.", new [] {"Elige el estilo de los paneles y tarjetas.","Choisissez le style des panneaux et des tuiles.","Выберите стиль панелей и плиток лаунчера."} },
        { "Navy Gradient", new [] {"Degradado azul marino","Dégradé bleu nuit","Тёмно-синий градиент"} },
        { "Tactical Modern Warfare", new [] {"Modern Warfare táctico","Modern Warfare tactique","Тактическая Modern Warfare"} },
        { "Navy Dark", new [] {"Azul marino oscuro","Bleu nuit sombre","Тёмно-синий"} },
        { "Version", new [] {"Versión","Version","Версия"} },
        { "Offline mode", new [] {"Modo sin conexión","Mode hors ligne","Автономный режим"} },
        { "Unavailable in offline mode.", new [] {"No disponible sin conexión.","Indisponible hors ligne.","Недоступно в автономном режиме."} },
        { "Enabled by the startup flag.", new [] {"Activado por el parámetro de inicio.","Activé par l’option de démarrage.","Включено параметром запуска."} },
        { "Disable store links and Discord linking in this launcher.", new [] {"Desactiva los enlaces de tiendas y la conexión con Discord.","Désactivez les liens vers les boutiques et l’association Discord.","Отключите ссылки на магазины и подключение Discord."} },
        { "Store data beside the executable.", new [] {"Guarda los datos junto al ejecutable.","Stockez les données à côté de l’exécutable.","Хранить данные рядом с исполняемым файлом."} },
        { "Sidebar layout", new [] {"Diseño de la barra lateral","Disposition de la barre latérale","Вид боковой панели"} },
        { "Keep the sidebar expanded or switch to icons only.", new [] {"Mantén la barra lateral expandida o muestra solo los iconos.","Gardez la barre latérale déployée ou affichez seulement les icônes.","Оставьте боковую панель развёрнутой или показывайте только значки."} },
        { "Automatic", new [] {"Automático","Automatique","Автоматически"} },
        { "Expanded", new [] {"Expandido","Développé","Развёрнутая"} },
        { "Compact", new [] {"Compacto","Compact","Компактная"} },
        { "Reduce motion", new [] {"Reducir movimiento","Réduire les animations","Уменьшить движение"} },
        { "Disable animated hover feedback.", new [] {"Desactiva la animación al pasar el puntero.","Désactivez l’animation au survol.","Отключите анимацию при наведении указателя."} },
        { "Off", new [] {"No","Non","Выкл."} },
        { "On", new [] {"Sí","Oui","Вкл."} },
        { "Dark", new [] {"Oscuro","Sombre","Тёмная"} },
        { "Tactical Black Ops", new [] {"Black Ops táctico","Black Ops tactique","Тактическая Black Ops"} },
        { "Appearance", new [] {"Apariencia", "Apparence", "Внешний вид"} },
        { "Launcher", new [] {"Iniciador", "Lanceur", "Лаунчер"} },
        { "Maintenance", new [] {"Mantenimiento", "Maintenance", "Обслуживание"} },
        { "Manage your profile, appearance, and launch preferences.", new [] {"Gestiona tu perfil, apariencia y preferencias de inicio.", "Gérez votre profil, l’apparence et les préférences de lancement.", "Управляйте профилем, оформлением и параметрами запуска."} },
        { "Global name", new [] {"Nombre global", "Nom global", "Общее имя"} },
        { "Shown on the launcher home screen.", new [] {"Se muestra en la pantalla de inicio.", "Affiché sur l’écran d’accueil.", "Отображается на главном экране."} },
        { "Discord account", new [] {"Cuenta de Discord", "Compte Discord", "Аккаунт Discord"} },
        { "Save your Discord username on this PC.", new [] {"Guarda tu nombre de Discord en este equipo.", "Enregistrez votre pseudo Discord sur cet ordinateur.", "Сохраните имя Discord на этом компьютере."} },
        { "Accent color", new [] {"Color de acento", "Couleur d’accentuation", "Цвет акцента"} },
        { "Changes the selected navigation item and primary buttons.", new [] {"Cambia el color de la sección activa y de los botones principales.", "Modifie la couleur de la rubrique active et des boutons principaux.", "Меняет цвет активного раздела и основных кнопок."} },
        { "Game shortcut", new [] {"Acceso directo del juego", "Raccourci du jeu", "Ярлык игры"} },
        { "Select your Cold War shortcut or executable.", new [] {"Selecciona el acceso directo o ejecutable de Cold War.", "Sélectionnez le raccourci ou l’exécutable de Cold War.", "Выберите ярлык или исполняемый файл Cold War."} },
        { "Launch", new [] {"Inicio", "Accueil", "Главная"} },
        { "After pressing Play", new [] {"Después de pulsar Jugar", "Après avoir cliqué sur Jouer", "После нажатия «Играть»"} },
        { "Choose how the launcher behaves when starting Call of Duty.", new [] {"Elige qué hará el iniciador al abrir Call of Duty.", "Choisissez le comportement du lanceur au démarrage de Call of Duty.", "Выберите действие лаунчера при запуске Call of Duty."} },
        { "Keep launcher open", new [] {"Mantener abierto", "Laisser ouvert", "Оставить открытым"} },
        { "Minimize launcher", new [] {"Minimizar iniciador", "Réduire le lanceur", "Свернуть лаунчер"} },
        { "Close launcher", new [] {"Cerrar iniciador", "Fermer le lanceur", "Закрыть лаунчер"} },
        { "Startup flags", new [] {"Parámetros de inicio", "Options de démarrage", "Параметры запуска"} },
        { "Open a specific page from a Windows shortcut.", new [] {"Abre una página desde un acceso directo de Windows.", "Ouvrez une page depuis un raccourci Windows.", "Откройте нужную страницу через ярлык Windows."} },
        { "View flags", new [] {"Ver parámetros", "Voir les options", "Показать параметры"} },
        { "Launch activity", new [] {"Actividad de inicio", "Activité de lancement", "Журнал запусков"} },
        { "View recent launch requests and errors.", new [] {"Consulta los intentos de inicio y errores recientes.", "Consultez les tentatives de lancement et les erreurs récentes.", "Посмотрите последние попытки запуска и ошибки."} },
        { "Show console", new [] {"Mostrar consola", "Afficher la console", "Показать консоль"} },
        { "Log files", new [] {"Archivos de registro", "Fichiers journaux", "Файлы журнала"} },
        { "Open the folder containing launcher logs.", new [] {"Abre la carpeta de registros del iniciador.", "Ouvrez le dossier des journaux du lanceur.", "Откройте папку журналов лаунчера."} },
        { "Open folder", new [] {"Abrir carpeta", "Ouvrir le dossier", "Открыть папку"} },
        { "Reset preferences", new [] {"Restablecer preferencias", "Réinitialiser les préférences", "Сбросить настройки"} },
        { "Restore defaults and keep your saved contacts, lobbies, and game shortcut.", new [] {"Restaura la configuración sin borrar tus contactos, salas ni acceso directo.", "Rétablissez les réglages en conservant vos contacts, salons et raccourci.", "Восстановите настройки, сохранив контакты, лобби и ярлык игры."} },
        { "Reset", new [] {"Restablecer", "Réinitialiser", "Сбросить"} },
        { "Save", new [] {"Guardar", "Enregistrer", "Сохранить"} },
        { "Copy connect command", new [] {"Copiar comando de conexión","Copier la commande de connexion","Копировать команду подключения"} },
        { "Copied: {0}", new [] {"Copiado: {0}","Copié : {0}","Скопировано: {0}"} },
        { "Could not copy the connect command.", new [] {"No se pudo copiar el comando de conexión.","Impossible de copier la commande de connexion.","Не удалось скопировать команду подключения."} },
        { "Copy", new [] {"Copiar","Copier","Копировать"} },
        { "Browse", new [] {"Examinar", "Parcourir", "Обзор"} },
        { "Choose the Cold War shortcut or executable on this PC.", new [] {"Elige el acceso directo o ejecutable de Cold War en este equipo.", "Choisissez le raccourci ou l’exécutable de Cold War sur cet ordinateur.", "Выберите ярлык или исполняемый файл Cold War на этом компьютере."} },
        { "Play Cold War", new [] {"Jugar a Cold War", "Jouer à Cold War", "Играть в Cold War"} },
        { "Last launched", new [] {"Último inicio", "Dernier lancement", "Последний запуск"} },
        { "Install Black Ops Cold War", new [] {"Instalar Black Ops Cold War", "Installer Black Ops Cold War", "Установить Black Ops Cold War"} },
        { "Use your game store to install Cold War, then link your shortcut.", new [] {"Instala Cold War desde tu tienda y luego vincula el acceso directo.", "Installez Cold War depuis votre boutique, puis associez le raccourci.", "Установите Cold War из магазина и укажите ярлык."} },
        { "Saved friends", new [] {"Amigos guardados", "Amis enregistrés", "Сохранённые друзья"} },
        { "Keep your squad's Activision IDs on this PC. Enter one per line.", new [] {"Guarda los ID de Activision de tu equipo, uno por línea.", "Enregistrez les identifiants Activision de votre équipe, un par ligne.", "Сохраните идентификаторы Activision своей команды, по одному на строку."} },
        { "Activision IDs", new [] {"ID de Activision", "Identifiants Activision", "Идентификаторы Activision"} },
        { "Save friends", new [] {"Guardar amigos", "Enregistrer les amis", "Сохранить друзей"} },
        { "Save lobby details and community links for your next session.", new [] {"Guarda los detalles de las salas y enlaces para tu próxima partida.", "Enregistrez les détails et liens de vos salons pour la prochaine partie.", "Сохраните сведения о лобби и ссылки для следующей игры."} },
        { "Add lobby", new [] {"Añadir sala", "Ajouter un salon", "Добавить лобби"} },
        { "No saved lobbies", new [] {"No hay salas guardadas", "Aucun salon enregistré", "Нет сохранённых лобби"} },
        { "Add a name and details such as a host, mode, or meetup time.", new [] {"Añade un nombre y datos como anfitrión, modo u hora.", "Ajoutez un nom et des détails comme l’hôte, le mode ou l’heure.", "Укажите название, организатора, режим или время встречи."} },
        { "Edit", new [] {"Editar", "Modifier", "Изменить"} },
        { "Remove", new [] {"Eliminar", "Supprimer", "Удалить"} },
        { "Open link", new [] {"Abrir enlace", "Ouvrir le lien", "Открыть ссылку"} },
        { "Lobby name", new [] {"Nombre de la sala", "Nom du salon", "Название лобби"} },
        { "Details", new [] {"Detalles", "Détails", "Подробности"} },
        { "Community link (optional)", new [] {"Enlace de la comunidad (opcional)", "Lien communautaire (facultatif)", "Ссылка сообщества (необязательно)"} },
        { "Save lobby", new [] {"Guardar sala", "Enregistrer le salon", "Сохранить лобби"} },
        { "Cancel", new [] {"Cancelar", "Annuler", "Отмена"} },
    };
    int LanguageIndex {
        get {
            switch (Data.Language) {
                case "Español": return 0;
                case "Français": return 1;
                case "Русский": return 2;
                default: return -1;
            }
        }
    }
    static readonly CultureInfo[] InterfaceCultures = { CultureInfo.GetCultureInfo("es-ES"),
        CultureInfo.GetCultureInfo("fr-FR"), CultureInfo.GetCultureInfo("ru-RU") };
    CultureInfo InterfaceCulture {
        get {
            int language = LanguageIndex;
            return language < 0 ? CultureInfo.GetCultureInfo("en-US") : InterfaceCultures[language];
        }
    }
    string T(string text) {
        int index = LanguageIndex;
        string[] localized;
        return index >= 0 && text != null && Translations.TryGetValue(text,out localized) ? localized[index] : text;
    }
    string LastLaunchText() {
        DateTimeOffset date;
        return DateTimeOffset.TryParseExact(Data.LastPlayed,"o",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)
            ? date.ToLocalTime().ToString("g",InterfaceCulture) : Data.LastPlayed;
    }
    bool TacticalType { get { return Tactical && Data.Language != "Русский"; } }
    Label PageHeading(string title) {
        var label = Copy(Tactical ? T(title).ToUpperInvariant() : title,23,Ink,true);
        if (TacticalType) {
            label.Font = TacticalFonts.Get(25,true);
            label.UseCompatibleTextRendering = false;
        }
        return label;
    }

    Label Copy(string text, float size, Color color, bool bold = false) {
        return new Label { Text = T(text), AutoSize = true, ForeColor = color,
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(0,4,0,4) };
    }
    Button Action(string text, Action click, bool primary = false) {
        var button = new LauncherButton { Primary = primary, Tactical = Tactical, AccentEnd = AccentEnd, ReduceMotion = Data.ReduceMotion, Text = T(text), AutoSize = true, Height = 40, MinimumSize = new Size(100,40),
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Padding = new Padding(12,0,12,0),
            BackColor = primary ? Accent : NeutralButton,
            ForeColor = primary ? (Tactical ? Base : Color.White) : Ink, Margin = new Padding(0,0,9,6) };
        button.FlatAppearance.BorderSize = 0;
        button.Click += delegate { click(); };
        return button;
    }
    FlowLayoutPanel Stack(Color background, Padding padding) {
        return new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = background, Padding = padding };
    }
    FlowLayoutPanel Row(params Control[] controls) {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent, Margin = new Padding(0,12,0,0) };
        row.Controls.AddRange(controls);
        return row;
    }
    void BuildChrome() {
        NavigationHints = new ToolTip { InitialDelay = 375 };
        GameStatusTimer = new Timer { Interval = 3000 };
        GameStatusTimer.Tick += delegate { RefreshVisibleGameStatus(); };
        Activated += delegate {
            RefreshVisibleGameStatus();
            if (RenderedPage == "Library") StartPlayerCountPolling();
        };
        Shown += delegate { GameStatusTimer.Start(); };
        Disposed += delegate { if (DiscordPending != null) DiscordPending.Cancel(); if (WorldWarIIAuthPending != null) WorldWarIIAuthPending.Cancel(); GameStatusTimer.Dispose(); NavigationHints.Dispose(); };

        Sidebar = new SidebarSurface(delegate { return Tactical; }, delegate { return !Tactical && !Dark && !NavyDark; }) {
            Dock = DockStyle.Fill, BackColor = Card, Padding = new Padding(11,17,11,10)
        };
        var utilities = new Panel { Dock = DockStyle.Bottom, Height = 49, BackColor = Color.Transparent };
        utilities.Controls.Add(Nav("Settings","Settings",DockStyle.Fill));
        HelpShortcut = (LauncherButton)Nav("Support","Help",DockStyle.Right);
        HelpShortcut.Width = 38;
        utilities.Controls.Add(HelpShortcut);
        Sidebar.Controls.Add(utilities);
        SidebarGames = new Panel { Dock = DockStyle.Top, Height = 0, BackColor = Card };
        Sidebar.Controls.Add(SidebarGames);
        Sidebar.Controls.Add(Nav("Discord","Discord"));
        Sidebar.Controls.Add(Nav("Mods","Mods"));
        Sidebar.Controls.Add(Nav("Servers","Servers"));
        Sidebar.Controls.Add(Nav("Library","Library"));
        Sidebar.Controls.Add(Nav("Home","Launch"));
        SidebarBadge = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Color.Transparent, Padding = new Padding(0,0,0,7) };
        var lowerDivider = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(53,53,67) };
        Sidebar.Controls.Add(lowerDivider);
        Sidebar.Controls.SetChildIndex(lowerDivider,0);
        SidebarCredit = Copy("Designed By Nexaryse",8,Muted);
        SidebarCredit.AutoSize = false;
        SidebarCredit.Dock = DockStyle.Bottom;
        SidebarCredit.TextAlign = ContentAlignment.MiddleCenter;
        SidebarCredit.BackColor = Color.Transparent;
        SidebarCredit.AccessibleName = "Designed By Nexaryse";
        Sidebar.Controls.Add(SidebarCredit);
        Sidebar.Controls.SetChildIndex(SidebarCredit,0);
        Image artwork;
        using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("LauncherArtwork.png"))
        using (var source = Image.FromStream(stream)) artwork = new Bitmap(source);
        SidebarIcon = new PictureBox { Image = artwork, SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(2,4), Size = new Size(44,44), BackColor = Color.Transparent, AccessibleName = "PERSEUS" };
        SidebarIcon.Disposed += delegate { artwork.Dispose(); };
        SidebarName = new Label { Text = "PERSEUS", Font = BrandFont,
            ForeColor = Ink, Location = new Point(56,10), AutoSize = true, BackColor = Color.Transparent };
        SidebarSubtitle = new Label { Text = "LAUNCHER", Font = new Font("Segoe UI",7,FontStyle.Regular),
            ForeColor = Muted, Location = new Point(57,29), AutoSize = true, BackColor = Color.Transparent };
        SidebarBadge.Controls.Add(SidebarName);
        DrawTacticalPrefix(SidebarSubtitle);
        SidebarBadge.Controls.Add(SidebarSubtitle);
        SidebarBadge.Controls.Add(SidebarIcon);
        var upperDivider = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(53,53,67) };
        SidebarBadge.Controls.Add(upperDivider);
        Sidebar.Controls.Add(SidebarBadge);
        Surface.Decorate(Sidebar,16,Color.FromArgb(54,54,70),dynamicTactical:delegate { return Tactical; });
        SidebarFrame = new Panel { Dock = DockStyle.Left, Width = 246, BackColor = Base, Padding = new Padding(6,14,0,8) };
        SidebarFrame.Controls.Add(Sidebar);
        Controls.Add(SidebarFrame);
        WindowTitleBar = TitleBar();
        Controls.Add(WindowTitleBar);
    }

    bool SwitchingPage;
    void ShowPage() {
        if (SwitchingPage) return;
        SwitchingPage = true;
        try {
            RenderPage();
        } finally {
            SwitchingPage = false;
        }
    }
    bool HasTacticalWindowInset { get { return Tactical && WindowState != FormWindowState.Maximized; } }
    int SidebarWidth(bool compact) { return (compact ? 76 : 246) + (HasTacticalWindowInset ? 8 : 0); }
    bool CompactSidebar { get { return Data.SidebarMode == "Compact"; } }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        if (WindowState == FormWindowState.Minimized) return;
        if (SidebarFrame != null && !SwitchingPage) UpdateSidebarLayout();
        UpdateMaximizeWindowButton();
    }

    void UpdateSidebarLayout() {
        if (UpdatingSidebar || WindowState == FormWindowState.Minimized) return;
        UpdatingSidebar = true;
        bool resize = SidebarFrame.Width != SidebarWidth(CompactSidebar);
        SuspendLayout();
        Sidebar.SuspendLayout();
        if (Body != null) Body.SuspendLayout();
        try {
            ApplySidebarLayout();
        } finally {
            try {
                if (Body != null) Body.ResumeLayout(false);
                Sidebar.ResumeLayout(true);
                ResumeLayout(true);
                UpdatingSidebar = false;
                if (resize && !SwitchingPage) Fit();
            } finally {
                UpdatingSidebar = false;
            }
        }
    }

    void ApplySidebarLayout() {
        bool compact = CompactSidebar;
        int width = SidebarWidth(compact);
        if (SidebarFrame.Width != width) SidebarFrame.Width = width;
        SidebarFrame.Padding = new Padding(HasTacticalWindowInset ? 14 : 6,14,0,8);
        WindowTitleBar.Height = HasTacticalWindowInset ? 42 : 34;
        WindowTitleBar.Padding = new Padding(0,0,HasTacticalWindowInset ? 15 : 7,0);

        SidebarCredit.Text = compact ? "Designed By\nNexaryse" : "Designed By Nexaryse";
        SidebarCredit.Height = compact ? 34 : 25;
        SidebarCredit.ForeColor = Muted;
        SidebarName.Visible = !compact;
        SidebarName.Font = TacticalType ? TacticalFonts.Get(12,true) : BrandFont;
        SidebarName.UseCompatibleTextRendering = false;

        SidebarSubtitle.Visible = !compact;
        SidebarSubtitle.ForeColor = Muted;
        HelpShortcut.Visible = !compact;
        SidebarSubtitle.Text = T("Launcher").ToUpperInvariant();
        SidebarSubtitle.Padding = Tactical ? new Padding(18,0,0,0) : Padding.Empty;
        foreach (var button in NavigationButtons.Values) {
            button.IconOnly = compact || ReferenceEquals(button,HelpShortcut);
            NavigationHints.SetToolTip(button,button.IconOnly ? button.AccessibleName : "");
            button.Invalidate();
        }
    }

    void RenderPage() {
        int scroll = Body != null && RenderedPage == Page ? Body.ScrollOffset : 0;
        SuspendLayout();
        try {
            if (Sidebar == null) BuildChrome();
            if (Page == "Install" || Data.UseSteamInstall) {
                SteamInstallFolder = FindSteamInstall();
            }
            SidebarFrame.BackColor = Base;
            SidebarFrame.Padding = new Padding(Tactical ? 14 : 6,14,0,8);
            WindowTitleBar.Height = Tactical ? 42 : 34;
            WindowTitleBar.Padding = new Padding(0,0,Tactical ? 15 : 7,0);
            WindowTitleBar.BackColor = Tactical ? Color.FromArgb(8,9,7) : Color.Black;
            TitleWordmark.Invalidate();
            foreach (var control in WindowTitleBar.Controls.OfType<Button>()) {
                control.AccessibleName = T((string)control.Tag);
                control.Width = Tactical ? 36 : 34;
                control.FlatAppearance.MouseOverBackColor = Surface.Blend(WindowTitleBar.BackColor,Muted,.17f);
                control.FlatAppearance.MouseDownBackColor = Surface.Blend(WindowTitleBar.BackColor,Muted,.26f);
                control.BackColor = WindowTitleBar.BackColor;
                control.ForeColor = Muted;
            }
            Sidebar.BackColor = Card;
            Sidebar.Invalidate(true);
            BackColor = Base;
            var previous = PageHost;
            UpdateMaximizeWindowButton();
            Body = new ContentPanel(Tactical,Dark,NavyDark,Data.ReduceMotion || Page == "Settings");
            int rightMargin = Page == "Settings" ? 52 : Page == "Friends" ? 42 : 46;
            int topMargin = Tactical ? (Page == "Settings" ? 33 : 42) : 39;
            int bottomMargin = Page == "Settings" && Tactical ? 12 : 24;
            Pages = Stack(Color.Transparent,new Padding(50,topMargin,rightMargin,bottomMargin));
            Pages.AutoSize = false;
            if (StartupError != null && Page != "Launch") Pages.Controls.Add(Copy(T("Could not read saved preferences.") + " " + StartupError,10,Color.Salmon));
            switch (Page) {
                case "Library": ShowLibrary(); break;
                case "Friends":
                    if (HostedSelfTest) ShowFriends();
                    else { Page = "Launch"; ShowLaunch(); }
                    break;
                case "Servers": ShowServers(); break;
                case "Mods": ShowMods(); break;
                case "Game": ShowGamePage(); break;
                case "Install": ShowInstall(); break;
                case "Help": ShowHelp(); break;
                case "Settings": ShowSettings(); break;
                default: ShowLaunch(); break;
            }
            Body.SetContent(Pages);
            PageHost = new ScrollHost(Body,Tactical,T("Vertical scroll position")) { Dock = DockStyle.Fill };
            Controls.Add(PageHost);
            PageHost.BringToFront();
            if (previous != null) previous.Dispose();
            RenderedPage = Page;
            foreach (var item in NavigationButtons) {
                var button = item.Value;
                string label = T((string)button.Tag);
                button.Text = Tactical ? label.ToUpperInvariant() : label;
                button.AccessibleName = label;
                button.Primary = item.Key == Page || (item.Key == "Library" && Page == "Game");
                button.Tactical = Tactical;
                button.AccentEnd = AccentEnd;
                button.Font = TacticalType ? TacticalFonts.Get(11,true) : NavFont;
                button.ReduceMotion = Data.ReduceMotion;
                button.BackColor = button.Primary ? Accent : Card;
                button.ForeColor = Muted;
                button.Invalidate();
            }
            UpdateSidebarLayout();
            UpdateInstalledShortcuts();
            Body.Resize += delegate(object sender,EventArgs e) {
                if (ReferenceEquals(sender,Body)) Fit();
            };
        } finally { ResumeLayout(true); }
        Fit();
        if (scroll > 0) Body.ScrollTo(scroll);
        if (Visible) RefreshDiscordPresence();
        PageHost.RefreshTrack();
    }
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);

    [DllImport("user32.dll",EntryPoint = "SendMessageW",CharSet = CharSet.Unicode)]
    static extern IntPtr SendTextMessage(IntPtr hwnd,int message,IntPtr wParam,string text);

    Panel TitleBar() {
        var bar = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.FromArgb(6,6,8) };
        var title = new WindowWordmark { Dock = DockStyle.Fill, Text = "PERSEUS", AccessibleName = "PERSEUS",
            Palette = delegate { return new[] { Muted, Accent }; }, IsTactical = delegate { return Tactical; } };
        TitleWordmark = title;
        title.MouseDown += delegate(object sender,MouseEventArgs e) {
            if (e.Button != MouseButtons.Left || e.Clicks > 1) return;
            ReleaseCapture();
            SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
        };
        title.DoubleClick += delegate { ToggleMaximize(); };
        bar.Controls.Add(title);
        BarButton(bar,"\uE921","Minimize window",MinimizeWindow);
        MaximizeWindowButton = BarButton(bar,"\uE922","Maximize window",ToggleMaximize);
        UpdateMaximizeWindowButton();
        BarButton(bar,"\uE8BB","Close window",Close);
        return bar;
    }
    Button BarButton(Panel bar,string glyph,string label,Action click) {
        var button = new Button { Dock = DockStyle.Right, Width = 37, Text = glyph, Tag = label, AccessibleName = T(label),
            Font = new Font("Segoe MDL2 Assets",6), BackColor = bar.BackColor, ForeColor = Muted, FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderSize = 0;
        button.Click += delegate { click(); };
        bar.Controls.Add(button);
        return button;
    }
    void UpdateMaximizeWindowButton() {
        if (MaximizeWindowButton == null || WindowState == FormWindowState.Minimized) return;
        bool maximized = WindowState == FormWindowState.Maximized;
        MaximizeWindowButton.Text = maximized ? "\uE923" : "\uE922";
        MaximizeWindowButton.AccessibleName = T(maximized ? "Restore window" : "Maximize window");
    }
    protected override CreateParams CreateParams {
        get {
            var parameters = base.CreateParams;
            const int SystemMenu = 0x00080000, MinimizeBox = 0x00020000;
            parameters.Style |= SystemMenu | MinimizeBox;
            return parameters;
        }
    }
    void MinimizeWindow() {
        WindowState = FormWindowState.Minimized;
    }
    void ToggleMaximize() {
        MaximizedBounds = new Rectangle(Point.Empty,Screen.FromControl(this).Bounds.Size);
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        UpdateSidebarLayout();
        UpdateMaximizeWindowButton();
    }
    protected override bool ProcessCmdKey(ref Message message,Keys keyData) {
        if (Body != null && Body.ScrollRange > 0 && !(ActiveControl is TextBoxBase)) {
            int page = Math.Max(1,Body.ClientSize.Height - 36);
            switch (keyData) {
                case Keys.PageDown: Body.ScrollTo(Body.ScrollOffset + page); return true;
                case Keys.PageUp: Body.ScrollTo(Body.ScrollOffset - page); return true;
                case Keys.Home: Body.ScrollTo(0); return true;
                case Keys.End: Body.ScrollTo(Body.ScrollRange); return true;
            }
        }
        return base.ProcessCmdKey(ref message,keyData);
    }
    protected override void WndProc(ref Message message) {
        base.WndProc(ref message);
        if (message.Msg != 0x84 || WindowState != FormWindowState.Normal || message.Result != new IntPtr(1)) return;
        int packed = unchecked((int)message.LParam.ToInt64());
        var point = PointToClient(new Point((short)packed,(short)(packed >> 16)));
        bool left = point.X < 6, right = point.X >= ClientSize.Width - 6;
        bool top = point.Y < 6, bottom = point.Y >= ClientSize.Height - 6;
        if (top) message.Result = new IntPtr(left ? 13 : right ? 14 : 12);
        else if (bottom) message.Result = new IntPtr(left ? 16 : right ? 17 : 15);
        else if (left || right) message.Result = new IntPtr(left ? 10 : 11);
    }
    void NavigateToPage(string destination) {
        if (RenderedPage == destination) return;
        Page = destination;
        ShowPage();
    }

    Button Nav(string title,string destination,DockStyle dock = DockStyle.Top) {
        var button = Action(title,delegate {
            if (destination == "Discord") {
                OpenTarget(DiscordCommunityInvite);
                return;
            }
            NavigateToPage(destination);
        });
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.Dock = dock;
        button.Height = 48;
        var nav = (LauncherButton)button;
        nav.Navigation = true;
        nav.AutoSize = false;
        nav.MinimumSize = Size.Empty;
        nav.Tag = title;
        NavigationButtons.Add(destination,nav);
        nav.Glyph = destination;
        return button;
    }
    bool UsesSettingRows { get { return Page == "Settings" || Page == "Install" || Page == "Help"; } }

    void ShowHelp() {
        Pages.Controls.Add(PageHeading("Support"));
        Pages.Controls.Add(Copy("Get help with Cold War setup and launcher troubleshooting.",10,Muted));
        var setup = SettingsSection("Cold War setup");
        SettingRow(setup,"Game shortcut","Select your Cold War shortcut or executable.",Action("Open Install",delegate {
            Page = "Install";
            ShowPage();
        },true));
        var diagnostic = SettingsSection("Troubleshooting");
        SettingRow(diagnostic,"Launch activity","View recent launch requests and errors.",Action("Show console",ShowConsole));
        SettingRow(diagnostic,"Log files","Open the folder containing launcher logs.",Action("Open log folder",OpenLogs));
    }
    Panel LibraryCard(Bitmap artwork,string title,string action,Point location,Action activate) {
        var cover = new WallpaperPanel(artwork) { Size = new Size(220,330), Location = location, AccessibleName = title };
        if (Tactical) {
            Action clip = delegate {
                var previous = cover.Region;
                using (var shape = Surface.Outline(cover.ClientRectangle,13,true)) cover.Region = new Region(shape);
                if (previous != null) previous.Dispose();
            };
            cover.Resize += delegate { clip(); };
            clip();
        }
        var caption = Copy(title,11,Color.White,true);
        caption.BackColor = Color.Transparent;
        caption.Location = new Point(12,242);
        caption.AutoSize = false;
        caption.Size = new Size(196,37);
        caption.AutoEllipsis = true;
        var button = Action(action,activate,true);
        button.AutoSize = false;
        button.SetBounds(12,282,196,36);
        button.AccessibleName = title + " • " + T(action);
        ((LauncherButton)button).Chamfer = Tactical;
        cover.Controls.Add(caption);
        cover.Controls.Add(button);
        return cover;
    }

    string GameLinkDescription() {
        if (Data.UseSteamInstall) return T(SteamInstallFolder == null ?
            "The linked game installation is unavailable." : "Game installation linked");
        if (String.IsNullOrEmpty(Data.Target)) return T("Select your Cold War shortcut or executable.");
        return File.Exists(Data.Target) ? Data.Target : T("The selected shortcut or executable has moved.");
    }
    void RefreshVisibleGameStatus() {
        if (!Visible || SwitchingPage || WindowState == FormWindowState.Minimized) return;
        if (RenderedPage == "Install" || RenderedPage == "Launch" || RenderedPage == "Settings") {
            if (Data.UseSteamInstall) SteamInstallFolder = FindSteamInstall();
            if (RenderedPage == "Launch") RefreshHomeAction();
            else RefreshGameLinkText();
        }
    }
    void RefreshGameLinkText() {
        if (GameLinkText == null || GameLinkText.IsDisposed) return;
        string description = GameLinkDescription();
        if (GameLinkText.Text != description) GameLinkText.Text = description;
    }
    void RefreshHomeAction() {
        if (HomeAction == null || HomeAction.IsDisposed) return;
        if (!RenderedReady.SequenceEqual(LauncherCatalog.Where(CatalogReady).Select(game => game.Id))) { ShowPage(); return; }
        var featured = LauncherCatalog[FeaturedGame];
        if (HomeAction.Text != T(CatalogActionLabel(featured,CatalogReady(featured)))) UpdateCatalogAction(HomeAction,featured);
    }
    Button NetworkAction(string text,Action callback,bool primary = false) {
        var button = Action(text,callback,primary && !Offline);
        button.Enabled = !Offline;
        if (Offline) button.ForeColor = Muted;
        return button;
    }
    bool SaveContacts(List<string> contacts) {
        string previous = Data.FriendIds;
        Data.FriendIds = String.Join(Environment.NewLine,contacts);
        if (Save()) return true;
        Data.FriendIds = previous;
        return false;
    }
    void Fit() {
        if (PageHost == null || PageHost.IsDisposed || WindowState == FormWindowState.Minimized || Fitting || UpdatingSidebar || Body == null || Body.IsDisposed || Pages == null || Pages.IsDisposed) return;
        Fitting = true;
        try { FitContent(); }
        finally { Fitting = false; }
    }
    void FitContent() {
        int width = Math.Max(320, PageHost.ClientSize.Width - Pages.Padding.Horizontal);
        Pages.Width = PageHost.ClientSize.Width;
        int contentHeight = Pages.Padding.Vertical;
        foreach (Control item in Pages.Controls) {
            if (item is FlowLayoutPanel) {
                if (UsesSettingRows) {
                    int sectionHeight = (Tactical && Page == "Settings" ? 88 : 85) + (item.Controls.Count - 1) * 79;

                    item.Size = new Size(width, sectionHeight);
                    foreach (Control child in item.Controls) if (child is Panel) child.Width = width - 50;
                    if (Equals(item.Tag,"Maintenance")) item.Height = 85 + item.Controls.OfType<Panel>().Single().Height;
                    else item.Height = sectionHeight + item.Controls.OfType<SettingsTile>().Sum(tile => tile.Height - 69);
                } else {
                    item.MinimumSize = new Size(width,0);
                    item.MaximumSize = new Size(width,10000);
                    foreach (Control child in item.Controls) child.MaximumSize = new Size(width - 52,10000);
                }
            }
            if (Equals(item.Tag,"Server results")) item.Height = Math.Max(450,Body.ClientSize.Height-315);
            if ((item is Panel && !(item is FlowLayoutPanel)) || Equals(item.Tag,"SettingsHeading")) {
                int available = width - item.Margin.Horizontal;
                item.Width = Equals(item.Tag,"FriendsNarrowForm") ? Math.Min(440,available) : available;
            }
            item.PerformLayout();
            contentHeight += item.Height + item.Margin.Vertical;
        }
        Pages.Height = contentHeight;
        Body.ClampScrollOffset();
        if (PageHost != null) PageHost.RefreshTrack();
    }
    FlowLayoutPanel Box(string title, string subtitle) {
        var box = Stack(Card,new Padding(22,15,22,16));
        box.Margin = new Padding(0,12,0,4);
        if (!UsesSettingRows) Surface.Decorate(box,14,BorderColor,Tactical);
        box.Controls.Add(Copy(title,17,Ink,true));
        if (!String.IsNullOrWhiteSpace(subtitle)) box.Controls.Add(Copy(subtitle,10,Muted));
        Pages.Controls.Add(box);
        return box;
    }
    static string FindSteamInstall() {
        var install = ReadSteamInstallation();
        return install == null ? null : install.Folder;
    }
    static SteamInstallSnapshot ReadSteamInstallation(string appId, string executable) {
        try {
            var root = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            return ReadSteamInstallation(root,appId,executable);
        } catch (System.Security.SecurityException) {
            return null;
        }
    }
    static SteamInstallSnapshot ReadSteamInstallation() { return ReadSteamInstallation(SteamAppId,SteamGameExecutable); }
    static string FindSteamInstall(string root) {
        var install = ReadSteamInstallation(root);
        return install == null ? null : install.Folder;
    }
    static SteamInstallSnapshot ReadSteamInstallation(string root, string appId = SteamAppId, string executable = SteamGameExecutable) {
        if (String.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
        try {
            string list = Path.Combine(root,"steamapps","libraryfolders.vdf");
            if (File.Exists(list)) {
                foreach (Match match in Regex.Matches(File.ReadAllText(list),@"""path""\s*""([^""]+)""")) {
                    string location = match.Groups[1].Value.Replace(@"\\",@"\");
                    if (Path.IsPathRooted(location)) libraries.Add(location);
                }
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        SteamInstallSnapshot pending = null;
        foreach (string library in libraries) {
            try {
                string apps = Path.Combine(library,"steamapps");
                string manifest = Path.Combine(apps,"appmanifest_" + appId + ".acf");
                if (!File.Exists(manifest)) continue;
                string fields = File.ReadAllText(manifest);
                var flags = Regex.Match(fields,@"""StateFlags""\s*""(\d+)""",RegexOptions.IgnoreCase);
                var dir = Regex.Match(fields,@"""installdir""\s*""([^""]+)""",RegexOptions.IgnoreCase);
                int state;
                if (!flags.Success || !int.TryParse(flags.Groups[1].Value,out state) || !dir.Success) continue;
                var entry = new SteamInstallSnapshot {
                    Downloaded = ManifestBytes(fields,"BytesDownloaded"), Total = ManifestBytes(fields,"BytesToDownload")
                };
                if (pending == null || entry.Downloaded > pending.Downloaded) pending = entry;
                if ((state & 4) == 0) continue;
                string name = dir.Groups[1].Value;
                if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name == "." || name == "..") continue;
                string install = Path.Combine(apps,"common",name);
                if (File.Exists(Path.Combine(install,executable))) { entry.Folder = install; return entry; }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        return pending;
    }
    static long ManifestBytes(string manifest,string key) {
        Match match = Regex.Match(manifest,"^\\s*\"" + key + "\"\\s*\"(\\d+)\"",RegexOptions.Multiline);
        long value;
        return match.Success && Int64.TryParse(match.Groups[1].Value,out value) ? value : 0;
    }
    void LinkSteamInstall() {
        SteamInstallFolder = FindSteamInstall();
        if (SteamInstallFolder == null) { ShowPage(); return; }
        bool previous = Data.UseSteamInstall;
        Data.UseSteamInstall = true;
        if (!Save()) Data.UseSteamInstall = previous;
        ShowPage();
    }
    void Choose() {
        using (var picker = CreateGamePicker(FindSteamInstall())) {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            LinkLocalGame(picker.FileName,FindSteamInstall());
        }
    }
    OpenFileDialog CreateGamePicker(string steamFolder) {
        var picker = new OpenFileDialog {
            Title = T("Choose your Cold War shortcut or executable"),
            Filter = T("Game shortcuts and executables") + "|*.lnk;*.url;*.exe",
            CheckFileExists = true, RestoreDirectory = true
        };
        string steamTarget = steamFolder == null ? null : Path.Combine(steamFolder,SteamGameExecutable);
        string target = Data.UseSteamInstall && steamTarget != null ? steamTarget : Data.Target;
        string targetFolder = !String.IsNullOrEmpty(target) && Path.IsPathRooted(target) ? Path.GetDirectoryName(target) : null;
        if (!Directory.Exists(targetFolder)) {
            target = steamTarget;
            targetFolder = steamFolder;
        }
        if (Directory.Exists(targetFolder)) picker.InitialDirectory = targetFolder;
        if (File.Exists(target)) picker.FileName = Path.GetFileName(target);
        return picker;
    }
    static bool IsSteamGameExecutable(string path,string steamFolder) {
        return !String.IsNullOrEmpty(steamFolder) && String.Equals(Path.GetFullPath(path),
            Path.GetFullPath(Path.Combine(steamFolder,SteamGameExecutable)),StringComparison.OrdinalIgnoreCase);
    }
    void LinkLocalGame(string path,string steamFolder = null) {
        string previous = Data.Target;
        bool previousSteam = Data.UseSteamInstall;
        Data.Target = path;
        Data.UseSteamInstall = IsSteamGameExecutable(path,steamFolder);
        if (!Save()) {
            Data.Target = previous;
            Data.UseSteamInstall = previousSteam;
        }
        ShowPage();
    }
    void OpenTarget(string path, string arguments = "", bool wait = false) {
        using (var launched = Process.Start(new ProcessStartInfo(path,arguments) {
            WorkingDirectory = Path.IsPathRooted(path) ? Path.GetDirectoryName(path) : "",
            UseShellExecute = true, WindowStyle = wait ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
        })) {
            if (wait && (launched == null || !launched.WaitForExit(5000))) throw new InvalidOperationException("Test process did not exit.");
        }
    }
    void Play() {
        try {
            if (Data.UseSteamInstall) SteamInstallFolder = FindSteamInstall();
            if (!LinkedGame) throw new FileNotFoundException(T("The selected shortcut or executable has moved."));
            OpenTarget(Data.UseSteamInstall ? SteamRunUrl : Data.Target);
        } catch (Exception ex) { WriteLog("Launch failed: " + ex.Message); Error("Could not start Cold War.",ex); ShowPage(); return; }
        WriteLog("Launch requested for " + (Data.UseSteamInstall ? "Cold War via Steam" : Path.GetFileName(Data.Target)));
        Data.LastPlayed = DateTimeOffset.Now.ToString("o",CultureInfo.InvariantCulture);
        Save();
        if (Data.CloseOnPlay) Close();
        else {
            ShowPage();
            if (Data.MinimizeOnPlay) MinimizeWindow();
        }
    }
    const string DiscordOrigin = "http://127.0.0.1:42681/";
    const string DiscordRedirect = DiscordOrigin + "discord/callback";
    CancellationTokenSource DiscordPending;
    Label DiscordStatus;
    Button DiscordSettingsAction, DiscordFriendsAction;


    void DiscordLinkAction(bool settings) {
        if (DiscordPending != null) { DiscordPending.Cancel(); return; }
        if (String.IsNullOrEmpty(Data.DiscordUserId)) { LinkDiscord(); return; }
        if (settings) {
            try {
                if (File.Exists(DiscordTokenPath)) File.Delete(DiscordTokenPath);
                SaveDiscordProfile(null,null,Data.DiscordClientId);
            } catch (Exception ex) { Error("Could not unlink Discord.",ex); }
        }
        else { Page = "Settings"; ShowPage(); }
    }

    void RefreshDiscordLink() {
        bool pending = DiscordPending != null;
        bool linked = !String.IsNullOrEmpty(Data.DiscordUserId);
        if (DiscordStatus != null && !DiscordStatus.IsDisposed)
            DiscordStatus.Text = pending ? T("Waiting for authorization") : linked ? "@" + Data.DiscordUsername
                : T(Offline ? "Unavailable in offline mode." : "Not linked");
        if (DiscordSettingsAction != null && !DiscordSettingsAction.IsDisposed) {
            DiscordSettingsAction.Text = T(pending ? "Cancel" : linked ? "Unlink" : "Link");
            DiscordSettingsAction.Enabled = pending || linked || !Offline;
        }
        if (DiscordFriendsAction != null && !DiscordFriendsAction.IsDisposed) {
            DiscordFriendsAction.Text = T(pending ? "Cancel" : linked ? "Discord account" : "Link Discord");
            DiscordFriendsAction.Enabled = pending || linked || !Offline;
        }
    }

    static string DiscordApplicationId() {
        using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("DiscordPublicClient.txt"))
        using (var reader = new StreamReader(stream)) {
            var id = reader.ReadToEnd().Trim();
            if (!Regex.IsMatch(id,@"\A[0-9]{16,22}\z")) throw new InvalidDataException("Discord linking is not configured for this build.");
            return id;
        }
    }

    bool ConfirmDiscordLink() {
        using (var dialog = new Form { Text = T("Link Discord"), StartPosition = FormStartPosition.CenterParent,
            BackColor = Base, ForeColor = Ink, Font = Font, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false }) {
            var content = Stack(Card,new Padding(24));
            content.BorderStyle = BorderStyle.FixedSingle;
            content.MinimumSize = new Size(460,0);
            dialog.Controls.Add(content);
            content.Controls.Add(Copy("Link Discord",17,Ink,true));
            var message = Copy("Approve your identity and server membership access in Discord. PERSEUS stores tokens encrypted for your Windows account. If WWII server authorization is enabled, your token is sent to its configured HTTPS gate to request entry.",10,Muted);
            message.MaximumSize = new Size(410,0);
            content.Controls.Add(message);
            var next = Action("Continue with Discord",delegate { dialog.DialogResult = DialogResult.OK; },true);
            var cancel = Action("Cancel",delegate { dialog.DialogResult = DialogResult.Cancel; });
            content.Controls.Add(Row(next,cancel));
            dialog.AcceptButton = next;
            dialog.CancelButton = cancel;
            return dialog.ShowDialog(this) == DialogResult.OK;
        }
    }
    static string Base64Url(byte[] bytes) {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    }
    static string OAuthRandom() {
        var bytes = new byte[32];
        using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
        return Base64Url(bytes);
    }
    async Task<string> RequestDiscordCode(string clientId,string verifier,CancellationToken cancellation,
        Uri callback,Action<string> openBrowser) {
        using (var listener = new HttpListener()) {
            listener.Prefixes.Add(callback.GetLeftPart(UriPartial.Authority) + "/");
            listener.Start();
            string state = OAuthRandom();
            string challenge;
            using (var hash = SHA256.Create()) challenge = Base64Url(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            openBrowser("https://discord.com/oauth2/authorize?response_type=code&scope=" + Uri.EscapeDataString(WorldWarIIAuth.Scopes) + "&client_id=" + clientId +
                "&redirect_uri=" + Uri.EscapeDataString(callback.AbsoluteUri) + "&state=" + state +
                "&code_challenge_method=S256&code_challenge=" + challenge);
            var timeout = Task.Delay(TimeSpan.FromMinutes(3),cancellation);
            while (true) {
                var incoming = listener.GetContextAsync();
                if (await Task.WhenAny(incoming,timeout) != incoming) {
                    cancellation.ThrowIfCancellationRequested();
                    throw new TimeoutException(T("Discord authorization timed out."));
                }
                var responseContext = await incoming;
                bool valid = responseContext.Request.HttpMethod == "GET" && responseContext.Request.Url.AbsolutePath == callback.AbsolutePath &&
                    responseContext.Request.QueryString["state"] == state;
                byte[] response = Encoding.UTF8.GetBytes(T(valid ? "Return to PERSEUS." : "Invalid authorization request."));
                responseContext.Response.StatusCode = valid ? 200 : 400;
                responseContext.Response.ContentType = "text/plain; charset=utf-8";
                string code = valid ? responseContext.Request.QueryString["code"] : null;
                responseContext.Response.Close(response,false);
                if (valid) return code;
            }
        }
    }

    static Uri LoopbackFixtureAddress() {
        var socket = new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
        socket.Start();
        try { return new Uri("http://127.0.0.1:" + ((IPEndPoint)socket.LocalEndpoint).Port + "/discord/callback"); }
        finally { socket.Stop(); }
    }

    async Task VerifyDiscordCallback() {
        Uri callback = LoopbackFixtureAddress();
        using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(6)))
        using (var browser = new HttpClient()) {
            string authorizationUrl = null;
            var incoming = RequestDiscordCode(DiscordApplicationId(),OAuthRandom(),limit.Token,callback,
                delegate(string url) { authorizationUrl = url; });
            if (authorizationUrl == null || new Uri(authorizationUrl).Host != "discord.com")
                throw new InvalidDataException("The Discord authorization request was not created.");
            var state = Regex.Match(new Uri(authorizationUrl).Query,@"[?&]state=([A-Za-z0-9_-]+)");
            if (!state.Success) throw new InvalidDataException("Authorization state was missing.");
            using (var rejected = await browser.GetAsync(callback.AbsoluteUri + "?state=wrong&code=wrong",limit.Token)) {
                if (rejected.StatusCode != HttpStatusCode.BadRequest)
                    throw new InvalidDataException("The callback accepted an unrelated authorization response.");
            }
            using (var accepted = await browser.GetAsync(callback.AbsoluteUri + "?state=" + state.Groups[1].Value + "&code=fixture",limit.Token))
                accepted.EnsureSuccessStatusCode();
            if (await incoming != "fixture") throw new InvalidDataException("The matching callback was lost.");
        }
        callback = LoopbackFixtureAddress();
        using (var stop = new CancellationTokenSource()) {
            var canceled = RequestDiscordCode(DiscordApplicationId(),OAuthRandom(),stop.Token,callback,delegate {});
            stop.Cancel();
            try {
                await canceled;
                throw new InvalidDataException("The callback request did not cancel.");
            } catch (OperationCanceledException) {}
            using (var released = new HttpListener()) {
                released.Prefixes.Add(callback.GetLeftPart(UriPartial.Authority) + "/");
                released.Start();
            }
        }
    }
    async void LinkDiscord() {
        if (DiscordPending != null || Offline || !ConfirmDiscordLink()) return;
        var pending = new CancellationTokenSource();
        DiscordPending = pending;
        RefreshDiscordLink();
        Exception linkError = null;
        try {
            string clientId = DiscordApplicationId();
            string verifier = OAuthRandom();
            string code = await RequestDiscordCode(clientId,verifier,pending.Token,new Uri(DiscordRedirect),delegate(string uri) { OpenTarget(uri); });
            if (String.IsNullOrEmpty(code) || IsDisposed || Offline) return;
            var serializer = new JavaScriptSerializer();
            WorldWarIIAuth.Credentials credentials;
            using (var handler = new HttpClientHandler { AllowAutoRedirect = false })
            using (var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) }) {
                using (var form = new FormUrlEncodedContent(new Dictionary<string,string> {
                    {"grant_type","authorization_code"}, {"client_id",clientId}, {"code",code},
                    {"redirect_uri",DiscordRedirect}, {"code_verifier",verifier}
                }))
                using (var token = await http.PostAsync("https://discord.com/api/v10/oauth2/token",form,pending.Token)) {
                    token.EnsureSuccessStatusCode();
                    credentials = WorldWarIIAuth.Tokens(await token.Content.ReadAsStringAsync(),clientId,null,null);
                    http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",credentials.Access);
                }
                using (var account = await http.GetAsync("https://discord.com/api/v10/users/@me",pending.Token)) {
                    account.EnsureSuccessStatusCode();
                    var profile = serializer.Deserialize<Dictionary<string,object>>(await account.Content.ReadAsStringAsync());
                    if (IsDisposed || Offline) return;
                    credentials.User = (string)profile["id"];
                    if (!Regex.IsMatch(credentials.User ?? "",@"\A[0-9]{16,22}\z"))
                        throw new InvalidDataException("Discord returned an invalid account identity.");
                    WorldWarIIAuth.Save(DiscordTokenPath,credentials);
                    if (!SaveDiscordProfile(credentials.User,(string)profile["username"],clientId)) {
                        File.Delete(DiscordTokenPath);
                        throw new IOException("Could not save the Discord profile. Link Discord again.");
                    }
                }
            }
        } catch (OperationCanceledException) {
            if (!pending.IsCancellationRequested) linkError = new TimeoutException(T("Discord authorization timed out."));
        } catch (Exception ex) {
            linkError = ex;
        } finally {
            DiscordPending = null;
            pending.Dispose();
            if (!IsDisposed) RefreshDiscordLink();
        }
        if (linkError != null && !IsDisposed) Error(T("Could not link Discord."),linkError);
    }
    bool SaveDiscordProfile(string id,string username,string clientId) {
        string previousId = Data.DiscordUserId, previousName = Data.DiscordUsername, previousClient = Data.DiscordClientId;
        Data.DiscordUserId = id;
        Data.DiscordUsername = username;
        Data.DiscordClientId = clientId;
        if (Save()) {
            RefreshDiscordLink();
            return true;
        } else {
            Data.DiscordUserId = previousId;
            Data.DiscordUsername = previousName;
            Data.DiscordClientId = previousClient;
            return false;
        }
    }
    void ShowSettings() {
        var heading = PageHeading("Settings");
        heading.AutoSize = false;
        heading.Height = Tactical ? 42 : 44;
        heading.Tag = "SettingsHeading";
        if (Tactical) {
            heading.Paint += delegate(object sender,PaintEventArgs e) {
                int start = TextRenderer.MeasureText(heading.Text,heading.Font).Width + 14;
                if (heading.Width <= start) return;
                var rule = new Rectangle(start,21,heading.Width-start,1);
                using (var fade = new LinearGradientBrush(rule,BorderColor,Color.Transparent,0f))
                    e.Graphics.FillRectangle(fade,rule);
            };
        }
        Pages.Controls.Add(heading);
        Pages.Controls.Add(Copy("Manage your profile, appearance, and launch preferences.",10,Muted));
        var profile = SettingsSection("Player");
        var player = new TextBox { Width = 126, MaxLength = 48, Text = Data.PlayerName ?? "", ReadOnly = true,
            AccessibleName = T("Display name"), BackColor = Base, ForeColor = Ink, Margin = new Padding(0,8,8,0) };
        player.HandleCreated += delegate {
            const int SetCueBanner = 0x1501;
            SendTextMessage(player.Handle,SetCueBanner,IntPtr.Zero,T("Display name"));
        };
        var saveButton = Action("Save",delegate {
            if (player.ReadOnly) return;
            string previous = Data.PlayerName;
            Data.PlayerName = player.Text.Trim();
            if (Save()) ShowPage(); else Data.PlayerName = previous;
        });
        saveButton.Enabled = false;
        Button editButton = null;
        Action cancelEditing = delegate {
            player.ReadOnly = true;
            player.Text = Data.PlayerName ?? "";
            saveButton.Enabled = false;
            editButton.Text = T("Edit");
        };
        editButton = Action("Edit",delegate {
            if (!player.ReadOnly) { cancelEditing(); return; }
            player.ReadOnly = false;
            saveButton.Enabled = true;
            editButton.Text = T("Cancel");
            player.Focus();
            player.SelectAll();
        });
        player.KeyDown += delegate(object sender,KeyEventArgs e) {
            if (player.ReadOnly) return;
            if (e.KeyCode == Keys.Enter) {
                e.SuppressKeyPress = true;
                saveButton.PerformClick();
            } else if (e.KeyCode == Keys.Escape) {
                e.SuppressKeyPress = true;
                cancelEditing();
                editButton.Focus();
            }
        };
        var playerAvatar = new ProfileAvatar { AccessibleName = T("Player avatar"), Size = new Size(34,34), Margin = new Padding(0,3,8,0),
            BackColor = Color.Transparent, Initial = ProfileAvatar.GetInitial(Data.PlayerName), BadgeColor = Accent };
        SettingRow(profile,"Global name",String.IsNullOrEmpty(Data.ProfileHandle) ? T("Display name") : "@" + Data.ProfileHandle,
            Row(playerAvatar,FrameInput(player,132),saveButton,editButton));
        DiscordStatus = Copy("Not linked",10,Muted);
        DiscordStatus.Margin = new Padding(0,11,12,0);
        DiscordStatus.MaximumSize = new Size(265,37);
        DiscordSettingsAction = Action("Link",delegate { DiscordLinkAction(true); });
        DiscordSettingsAction.MinimumSize = new Size(140,40);
        SettingRow(profile,"Discord account","Connect your Discord account.",Row(DiscordStatus,DiscordSettingsAction));
        RefreshDiscordLink();
        var style = SettingsSection("Appearance");
        SelectOption(style,"Language","Choose the launcher interface language.",
            new [] {"English","Español","Français","Русский"},Data.Language ?? "English",delegate(string value) {
                UpdateSetting(Data.Language,value,delegate(string entry) { Data.Language = entry; });
            });
        SelectOption(style,"Theme","Choose the launcher’s panel and tile style.",
            new [] {"Tactical Black Ops","Tactical Modern Warfare","Dark","Navy Dark","Navy Gradient"},Data.InterfaceTheme ?? "Navy Gradient",delegate(string value) {
                UpdateSetting(Data.InterfaceTheme,value,delegate(string entry) { Data.InterfaceTheme = entry; });
            });
        if (!Tactical && !Dark && !NavyDark)
        SelectOption(style,"Accent color","Changes the selected navigation item and primary buttons.",
            new [] {"Indigo","Copper","Amber","Red","Graphite"},
            Data.Theme == "Violet" ? "Red" : Data.Theme == "Ice" ? "Copper" : Data.Theme ?? "Indigo", delegate(string value) {
                UpdateSetting(Data.Theme, value, delegate(string entry) { Data.Theme = entry; });
            });
        SelectOption(style,"Sidebar layout","Keep the sidebar expanded or switch to icons only.",
            new [] {"Expanded","Compact"},CompactSidebar ? "Compact" : "Expanded",delegate(string value) {
                UpdateSetting(Data.SidebarMode,value,delegate(string entry) { Data.SidebarMode = entry; });
            });
        SettingRow(style,"Reduce motion","Disable animated hover feedback.",ToggleSetting("Reduce motion",Data.ReduceMotion,delegate(bool value) { Data.ReduceMotion = value; }));
        var behavior = SettingsSection("Launcher");
        if (PresenceApplicationId != null) SettingRow(behavior,"Discord activity","Show PERSEUS in your Discord activity.",
            ToggleSetting("Discord activity",!Data.DisableDiscordPresence,delegate(bool value) { Data.DisableDiscordPresence = !value; }));
        SelectOption(behavior,"After pressing Play","Choose how the launcher behaves when starting Call of Duty.",new [] {"Keep launcher open","Minimize launcher","Close launcher"},
            Data.CloseOnPlay ? "Close launcher" : Data.MinimizeOnPlay ? "Minimize launcher" : "Keep launcher open",
            delegate(string value) {
                bool previousClose = Data.CloseOnPlay;
                bool previousMinimize = Data.MinimizeOnPlay;
                Data.CloseOnPlay = value == "Close launcher";
                Data.MinimizeOnPlay = value == "Minimize launcher";
                if (!Save()) { Data.CloseOnPlay = previousClose; Data.MinimizeOnPlay = previousMinimize; }
                ShowPage();
            });
        SettingRow(behavior,"Offline mode",OfflineSession ? "Enabled by the startup flag." : "Disable store links and Discord linking in this launcher.",
            ToggleSetting("Offline mode",Offline,delegate(bool value) { Data.OfflineMode = value; },OfflineSession));
        SettingRow(behavior,"Startup flags","Open a specific page from a Windows shortcut.",Action("View flags",delegate {
            ShowSettingsDialog("Startup flags",T("Add a flag after the executable path in a Windows shortcut.")
                + "\n\n--home       " + T("Home") + "\n--install     " + T("Install") + "\n--settings  " + T("Settings")
                + "\n--offline    " + T("Offline mode") + "\n--portable " + T("Store data beside the executable."),
                false);
        }));
        var maintenance = SettingsSection("Maintenance");
        maintenance.Tag = "Maintenance";
        var reset = (LauncherButton)Action("Reset preferences",ResetPreferences);
        reset.Destructive = true;
        reset.ForeColor = Color.FromArgb(255,170,175);
        reset.BackColor = Tactical ? Color.FromArgb(63,32,34) : Color.FromArgb(66,36,45);
        var tools = Row(reset,Action("Show console",ShowConsole),Action("Open log folder",OpenLogs),
            Action("Check for updates",delegate { CheckGitHubUpdate(true); },true));
        foreach (var button in tools.Controls.OfType<LauncherButton>()) {
            button.MinimumSize = new Size(160,42);
            button.Margin = new Padding(6,0,6,0);
            if (Tactical) {
                button.Text = button.Text.ToUpperInvariant();
                if (TacticalType) button.Font = TacticalFonts.Get(12,true);
            }
        }
        var actionStrip = new Panel { Height = 52, BackColor = Color.Transparent, Margin = new Padding(0,14,0,0) };
        actionStrip.Controls.Add(tools);
        foreach (var button in tools.Controls.OfType<LauncherButton>()) {
            button.AutoSize = false;
            if (!TacticalType) button.Font = Font;
            button.Size = new Size(Math.Max(160,TextRenderer.MeasureText(button.Text,button.Font).Width + 30),42);
        }
        int singleRowWidth = tools.Controls.Cast<Control>().Sum(button => button.Width + button.Margin.Horizontal);
        Action center = delegate {
            int available = actionStrip.ClientSize.Width;
            if (available < 1) return;
            bool wrap = available < singleRowWidth;
            tools.WrapContents = wrap;
            tools.AutoSize = false;
            tools.Size = new Size(Math.Min(singleRowWidth,available),wrap ? 88 : 42);
            tools.PerformLayout();
            int height = wrap ? 94 : 52;
            if (actionStrip.Height != height) actionStrip.Height = height;
            tools.Location = new Point(Math.Max(0,(available - tools.Width)/2),
                Math.Max(0,(height - tools.Height)/2));
        };
        actionStrip.SizeChanged += delegate { center(); };
        maintenance.Controls.Add(actionStrip);
        center();
        Pages.Controls.Add(SettingsFooter());
    }

    Panel SettingsFooter() {
        var footer = new Panel { Height = 103, BackColor = Color.Transparent, Margin = new Padding(0,21,0,0), Padding = new Padding(0,29,0,0) };
        AddFooterLine(footer,"Designed By Nexaryse",8,Muted);
        AddFooterLine(footer,T("Version") + " v" + LauncherBuild.Version,9,Muted);
        AddFooterLine(footer,"PERSEUS",9,Muted);
        return footer;
    }
    static readonly Font FooterVersionFont = new Font("Consolas",9);
    void AddFooterLine(Panel footer,string text,float size,Color color) {
        var line = Copy(text,size,color);
        line.AutoSize = false;
        line.Height = 21;
        if (Tactical && text.StartsWith(T("Version") + " ",StringComparison.Ordinal)) line.Font = FooterVersionFont;
        line.BackColor = Color.Transparent;
        line.TextAlign = ContentAlignment.MiddleCenter;
        line.Dock = DockStyle.Top;
        footer.Controls.Add(line);
    }
    void DrawTacticalPrefix(Label label) {
        label.Paint += delegate(object sender,PaintEventArgs e) {
            if (!Tactical) return;
            TextRenderer.DrawText(e.Graphics,"//",label.Font,new Rectangle(0,0,label.Padding.Left,label.Height),
                Accent,TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
        };
    }
    FlowLayoutPanel SettingsSection(string title) {
        var section = new SettingsSurface(Tactical,Dark,NavyDark) {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = false,
            Padding = Tactical && Page == "Settings" ? new Padding(25,21,25,23) : new Padding(24,23,24,23), Margin = new Padding(0,19,0,9), BackColor = Card
        };
        var heading = Copy(Tactical ? T(title).ToUpperInvariant() : title,11,Ink,true);
        if (Tactical) { heading.Padding = new Padding(18,0,0,0); DrawTacticalPrefix(heading); }
        heading.BackColor = Color.Transparent;
        if (TacticalType) { heading.Font = TacticalFonts.Get(13,true); heading.UseCompatibleTextRendering = false; }
        heading.Margin = new Padding(0,4,0,4);
        section.Controls.Add(heading);
        Surface.Decorate(section,18,BorderColor,Tactical);
        Pages.Controls.Add(section);
        return section;
    }
    Panel FrameInput(TextBox editor,int width) {
        var frame = new Panel { Size = new Size(width,36), BackColor = TileColor,
            Margin = new Padding(0,2,9,6) };
        Surface.Decorate(frame,Tactical ? 2 : 8,BorderColor);
        editor.BorderStyle = BorderStyle.None;
        editor.BackColor = frame.BackColor;
        editor.Location = new Point(10,9);
        editor.Width = width - 20;
        editor.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        frame.Controls.Add(editor);
        frame.Click += delegate { editor.Focus(); };
        editor.Enter += delegate { frame.Invalidate(); };
        editor.Leave += delegate { frame.Invalidate(); };
        frame.Paint += delegate(object sender,PaintEventArgs e) {
            if (!editor.Focused) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outline = Surface.Outline(new Rectangle(0,0,frame.Width-1,frame.Height-1),Tactical ? 2 : 8))
            using (var pen = new Pen(Accent)) e.Graphics.DrawPath(pen,outline);
        };
        return frame;
    }
    Label SettingRow(FlowLayoutPanel box,string title,string description,Control input) {
        var row = new SettingsTile(Tactical,Dark,NavyDark) { BackColor = TileColor,
            Size = new Size(485,69), Margin = new Padding(0,10,0,0) };
        var caption = Copy(title,11,Ink,true);
        caption.BackColor = Color.Transparent;
        caption.Location = new Point(13,12);
        var detail = Copy(description,9,Muted);
        detail.AutoEllipsis = true;
        detail.AutoSize = false;
        detail.BackColor = Color.Transparent;
        detail.Location = new Point(13,36);
        row.Controls.Add(caption);
        row.Controls.Add(detail);
        row.Controls.Add(input);
        if (Tactical) {
            var buttons = input is LauncherButton ? new[] { (LauncherButton)input } : input.Controls.OfType<LauncherButton>();
            foreach (LauncherButton button in buttons) {
                if (button.Dropdown || button.Segmented) continue;
                button.UppercaseLabel = true;
                if (TacticalType) button.Font = TacticalFonts.Get(12,true);
            }
        }
        bool arranging = false;
        Action align = delegate {
            if (arranging) return;
            arranging = true;
            int previousHeight = row.Height;
            try {
                var group = input as FlowLayoutPanel;
                int preferredWidth = group == null ? input.Width :
                    group.Padding.Horizontal + group.Controls.Cast<Control>().Sum(child => child.Width + child.Margin.Horizontal);
                bool stacked = preferredWidth + caption.Width + 48 > row.ClientSize.Width;
                if (group != null) {
                    group.WrapContents = stacked;
                    group.MaximumSize = stacked ? new Size(Math.Max(1,row.ClientSize.Width - 24),0) : Size.Empty;
                }
                Size size = group == null ? input.Size : group.GetPreferredSize(Size.Empty);
                row.Height = stacked ? 69 + size.Height : 69;
                input.Location = new Point(Math.Max(12,row.ClientSize.Width - size.Width - 12),
                    stacked ? 61 : Math.Max(0,(row.ClientSize.Height - size.Height)/2));
                detail.Size = new Size(Math.Max(1,stacked ? row.Width - 26 : input.Left - 26),stacked ? 25 : 32);
            } finally { arranging = false; }
            if (!SwitchingPage && row.Parent != null && row.Height != previousHeight) Fit();
        };
        Surface.Decorate(row,Tactical ? 2 : 9,Tactical ? Color.FromArgb(49,51,47) : BorderColor,
            highlighted:delegate { return row.Highlighted; });
        row.TrackInteraction(row);
        row.SizeChanged += delegate { align(); };
        input.SizeChanged += delegate { align(); };
        align();
        box.Controls.Add(row);
        return detail;
    }
    static readonly Font ToggleFont = new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel);
    Control ToggleSetting(string label,bool selected,Action<bool> assign,bool locked = false) {
        var choices = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false, Padding = new Padding(4), BackColor = NeutralButton, Margin = Padding.Empty };
        foreach (bool enabled in new [] {false,true}) {
            bool value = enabled;
            var button = (LauncherButton)Action(value ? "On" : "Off",delegate {
                if (selected == value) return;
                assign(value);
                if (Save()) ShowPage(); else assign(selected);
            },selected == value);
            button.AccessibleName = T(label) + ": " + button.Text;
            button.Enabled = !locked;
            button.MinimumSize = Size.Empty;
            button.AutoSize = false;
            button.Segmented = true;
            button.Text = button.Text.ToUpperInvariant();
            button.Font = ToggleFont;
            button.Size = new Size(49,27);
            if (selected != value) button.ForeColor = Muted;
            button.Padding = Padding.Empty;
            button.Margin = new Padding(0,0,value ? 0 : 4,0);
            choices.Controls.Add(button);
        }
        Surface.Decorate(choices,Tactical ? 2 : 8,BorderColor);
        return choices;
    }
    static readonly Font SettingsMenuFont = new Font("Segoe UI",12,FontStyle.Regular,GraphicsUnit.Pixel);
    void SelectOption(FlowLayoutPanel box, string label, string description, string[] options, string current, Action<string> changed) {
        string selection = Array.IndexOf(options,current) >= 0 ? current : options[0];
        const int fieldWidth = 200, itemHeight = 18, inset = 2;
        var menu = new ContextMenuStrip {
            AutoSize = false, Size = new Size(fieldWidth,options.Length * itemHeight + inset * 2),
            Padding = new Padding(inset), Font = SettingsMenuFont, BackColor = Card, ForeColor = Ink, ShowImageMargin = false,
            ShowCheckMargin = false, Renderer = new SettingsMenuRenderer(Card,BorderColor,Accent)
        };
        foreach (string option in options) {
            string value = option;
            var entry = new ToolStripMenuItem(T(value)) {
                Checked = value == selection, AutoSize = false, Size = new Size(fieldWidth - inset * 2,itemHeight),
                TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty, Padding = new Padding(9,0,4,0), ForeColor = Ink
            };
            entry.Click += delegate { if (value != selection) changed(value); };
            menu.Items.Add(entry);
        }
        LauncherButton trigger = null;
        trigger = (LauncherButton)Action(selection,delegate { menu.Show(trigger,new Point(0,trigger.Height),ToolStripDropDownDirection.BelowRight); });
        trigger.Dropdown = true;
        trigger.Width = fieldWidth;
        trigger.AutoSize = false;
        trigger.AccessibleName = T(label) + ", " + T(selection);
        trigger.ContextMenuStrip = menu;
        trigger.Disposed += delegate { menu.Dispose(); };
        SettingRow(box,label,description,trigger);
    }
    void UpdateSetting(string previous, string value, Action<string> assign) {
        assign(value);
        if (!Save()) assign(previous);
        ShowPage();
    }
    bool ShowSettingsDialog(string title,string message,bool confirmation) {
        using (var dialog = new Form {
            Text = T(title), StartPosition = FormStartPosition.CenterParent, BackColor = Base, ForeColor = Ink,
            Font = Font, FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
        }) {
            var content = Stack(Card,new Padding(26,22,26,22));
            content.BorderStyle = BorderStyle.FixedSingle;
            content.MinimumSize = new Size(480,0);
            dialog.Controls.Add(content);
            var heading = Copy(Tactical ? T(title).ToUpperInvariant() : title,14,Ink,true);
            if (Tactical) { heading.Padding = new Padding(21,0,0,0); DrawTacticalPrefix(heading); }
            content.Controls.Add(heading);
            content.Controls.Add(new Panel { Width = 426, Height = 1, BackColor = BorderColor, Margin = new Padding(0,6,0,2) });
            var bodyText = Copy(message,10,Muted);
            bodyText.MaximumSize = new Size(426,0);
            bodyText.Margin = new Padding(0,12,0,8);
            content.Controls.Add(bodyText);
            var dismiss = Action(confirmation ? "Cancel" : "OK",delegate {
                dialog.DialogResult = confirmation ? DialogResult.Cancel : DialogResult.OK;
            },!confirmation);
            dialog.AcceptButton = dismiss;
            dialog.CancelButton = dismiss;
            FlowLayoutPanel buttons;
            if (confirmation) {
                var reset = (LauncherButton)Action("Reset",delegate { dialog.DialogResult = DialogResult.Yes; });
                reset.Destructive = true;
                reset.ForeColor = Color.FromArgb(255,170,175);
                reset.BackColor = Tactical ? Color.FromArgb(63,32,34) : Color.FromArgb(66,36,45);
                buttons = Row(dismiss,reset);
            } else buttons = Row(dismiss);
            var actions = new Panel { Width = 426, Height = 47, Margin = new Padding(0,9,0,0) };
            buttons.Location = new Point(Math.Max(0,actions.Width-buttons.GetPreferredSize(Size.Empty).Width),0);
            actions.Controls.Add(buttons);
            content.Controls.Add(actions);
            dialog.Shown += delegate { dismiss.Focus(); };
            return dialog.ShowDialog(this) == DialogResult.Yes;
        }
    }
    void ResetPreferences() {
        if (!ShowSettingsDialog("Reset preferences",
            T("Reset the display name, appearance, and launcher behavior? Your game shortcut and contacts will be kept."), true)) return;
        LauncherData previous = Data;
        Data = new LauncherData { InterfaceTheme = DefaultInterfaceTheme, Target = previous.Target, UseSteamInstall = previous.UseSteamInstall, LastPlayed = previous.LastPlayed, Lobbies = previous.Lobbies, GamePlacements = previous.GamePlacements, BlackOpsIIPath = previous.BlackOpsIIPath, ProfileHandle = previous.ProfileHandle, PlayerName = previous.PlayerName, ProfileAvatarUrl = previous.ProfileAvatarUrl, ProfileAbout = previous.ProfileAbout, ProfileGame = previous.ProfileGame, ProfileColour = previous.ProfileColour, FriendIds = previous.FriendIds, ServerFavorites = previous.ServerFavorites, DiscordUsername = previous.DiscordUsername, DiscordUserId = previous.DiscordUserId, DiscordClientId = previous.DiscordClientId };
        if (!Save()) Data = previous;
        ShowPage();
    }
    static string LogPath { get { return Path.Combine(Folder,"Logs","launcher.log"); } }
    void WriteLog(string message) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath, DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + "  " +
                message.Replace("\r"," ").Replace("\n"," ") + Environment.NewLine);
        } catch (Exception ex) { Error("Could not write to the launch log.",ex); }
    }
    void ShowConsole() {
        try {
            using (var dialog = new Form { Text = T("Launcher console"), Size = new Size(740,440),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false })
            using (var output = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Both, WordWrap = false, BackColor = Base, ForeColor = Ink,
                Font = new Font("Consolas",11) }) {
                output.Text = File.Exists(LogPath) ? File.ReadAllText(LogPath) : T("No launch activity recorded yet.");
                dialog.Controls.Add(output);
                dialog.ShowDialog(this);
            }
        } catch (Exception ex) { Error("Could not read the launch log.",ex); }
    }
    void OpenLogs() {
        try {
            string directory = Path.GetDirectoryName(LogPath);
            Directory.CreateDirectory(directory);
            OpenTarget(directory);
        } catch (Exception ex) { Error("Could not open the log folder.",ex); }
    }
    TextBox Field(FlowLayoutPanel stack,string label,string value,int limit) {
        stack.Controls.Add(Copy(label,10,Muted));
        var field = new TextBox { Width = 440, BackColor = Card, ForeColor = Ink, Text = value, MaxLength = limit,
            Margin = new Padding(0,0,0,10) };
        stack.Controls.Add(field);
        return field;
    }
}
class ProfileAvatar : Control {
    Bitmap customArtwork;
    internal void SetCustomArtwork(Bitmap artwork) {
        if (customArtwork != null) customArtwork.Dispose();
        customArtwork = artwork;
        Invalidate();
    }
    protected override void Dispose(bool disposing) {
        if (disposing && customArtwork != null) customArtwork.Dispose();
        base.Dispose(disposing);
    }
    public string Initial;
    public Color BadgeColor = Color.FromArgb(235,145,35);
    public ProfileAvatar() {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
    }
    internal static string GetInitial(string name) {
        return String.IsNullOrWhiteSpace(name) ? "" :
            StringInfo.GetNextTextElement(name.Trim()).ToUpper(CultureInfo.CurrentCulture);
    }
    protected override void OnPaint(PaintEventArgs e) {
        int size = Math.Min(ClientSize.Width,ClientSize.Height);
        if (size < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (customArtwork == null) {
            using (var fill = new SolidBrush(BadgeColor)) e.Graphics.FillEllipse(fill,.5f,.5f,size-1f,size-1f);
            Color ink = BadgeColor.GetBrightness() >= .5f ? Color.FromArgb(25,20,15) : Color.White;
            if (String.IsNullOrEmpty(Initial)) {
                SidebarIcons.Draw(e.Graphics,"Friends",new Rectangle(0,0,size,size),ink);
            } else {
                using (var font = new Font("Segoe UI",size*.43f,FontStyle.Bold,GraphicsUnit.Pixel))
                    TextRenderer.DrawText(e.Graphics,Initial,font,new Rectangle(0,0,size,size),ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        } else {
            using (var brush = new TextureBrush(customArtwork,WrapMode.Clamp)) {
                brush.ScaleTransform((float)size / customArtwork.Width,(float)size / customArtwork.Height);
                e.Graphics.FillEllipse(brush,.5f,.5f,size-1f,size-1f);
            }
        }
        using (var edge = new Pen(Color.FromArgb(85,114,113,141)))
            e.Graphics.DrawEllipse(edge,.5f,.5f,size-1f,size-1f);
    }
}
class SettingsMenuRenderer : ToolStripRenderer {
    readonly Color Background, Border, Accent;
    public SettingsMenuRenderer(Color background,Color border,Color accent) {
        Background = background; Border = border; Accent = accent;
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
        using (var brush = new SolidBrush(Background)) e.Graphics.FillRectangle(brush,e.AffectedBounds);
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
        using (var pen = new Pen(Border)) e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
        var entry = e.Item as ToolStripMenuItem;
        bool current = entry != null && entry.Checked;
        if (!e.Item.Selected && !current) return;
        using (var highlight = new SolidBrush(Color.FromArgb(e.Item.Selected ? 81 : 40,Accent)))
            e.Graphics.FillRectangle(highlight,new Rectangle(Point.Empty,e.Item.Size));
        if (current) using (var indicator = new SolidBrush(Accent))
            e.Graphics.FillRectangle(indicator,0,5,2,e.Item.Height-10);
    }
}
static class NavyVisual {
    static readonly Color Start = Color.FromArgb(26,26,46);
    static readonly Color Middle = Color.FromArgb(10,10,15);
    static readonly Color End = Color.FromArgb(7,7,12);
    static readonly Bitmap Gradient = CreateGradient();
    static Bitmap CreateGradient() {
        var image = new Bitmap(256,256);
        for (int y=0; y<image.Height; y++) {
            for (int x=0; x<image.Width; x++)
                image.SetPixel(x,y,ColorAt(x/(double)(image.Width-1),y/(double)(image.Height-1)));
        }
        return image;
    }
    internal static Color ColorAt(double x,double y) {
        double distance = Math.Min(1,Math.Sqrt((x*x+y*y)/2));
        Color a = distance <= .55 ? Start : Middle;
        Color b = distance <= .55 ? Middle : End;
        double blend = distance <= .55 ? distance/.55 : (distance-.55)/.45;
        return Color.FromArgb(
            (int)Math.Round(a.R+(b.R-a.R)*blend),
            (int)Math.Round(a.G+(b.G-a.G)*blend),
            (int)Math.Round(a.B+(b.B-a.B)*blend));
    }
    public static void Paint(Control surface,Graphics graphics,int sectionLayers,int radius = 0,bool highlighted = false) {
        Form owner = surface.FindForm();
        if (owner == null || owner.ClientSize.Width < 1 || owner.ClientSize.Height < 1) {
            graphics.Clear(Color.FromArgb(16,16,24));
            return;
        }
        Point offset = owner.PointToClient(surface.PointToScreen(Point.Empty));
        var destination = surface.ClientRectangle;
        float sx = (Gradient.Width-1)/(float)owner.ClientSize.Width;
        float sy = (Gradient.Height-1)/(float)owner.ClientSize.Height;
        var source = new RectangleF(offset.X*sx,offset.Y*sy,destination.Width*sx,destination.Height*sy);
        var previous = graphics.InterpolationMode;
        graphics.InterpolationMode = InterpolationMode.Bilinear;
        graphics.DrawImage(Gradient,destination,source,GraphicsUnit.Pixel);
        graphics.InterpolationMode = previous;
        if (sectionLayers == 0) return;
        if (sectionLayers == 2) using (var underlying = new SolidBrush(Color.FromArgb(13,Color.White)))
            graphics.FillRectangle(underlying,destination);
        using (var surfaceShape = Surface.Outline(destination,radius))
        using (var tint = new SolidBrush(Color.FromArgb(sectionLayers == 1 ? 13 : highlighted ? 25 : 8,Color.White)))
            graphics.FillPath(tint,surfaceShape);
    }
}
sealed class SidebarSurface : Panel {
    readonly Func<bool> Tactical, NavyGradient;
    public SidebarSurface(Func<bool> tactical,Func<bool> navyGradient) {
        Tactical = tactical;
        NavyGradient = navyGradient;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e) {
        if (Width < 1 || Height < 1) return;
        if (NavyGradient()) { NavyVisual.Paint(this,e.Graphics,1,16); return; }
        base.OnPaintBackground(e);
        if (Tactical()) Surface.Scanlines(e.Graphics,ClientRectangle);
    }
}
class SettingsSurface : FlowLayoutPanel {
    readonly bool Tactical, Dark, NavyDark;
    public SettingsSurface(bool tactical,bool dark,bool navyDark) { Tactical = tactical; Dark = dark; NavyDark = navyDark; DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e) {
        if (Width < 1 || Height < 1) return;
        if (!Tactical && !Dark && !NavyDark) { NavyVisual.Paint(this,e.Graphics,1,18); return; }
        using (var gradient = new LinearGradientBrush(ClientRectangle,
            Tactical ? Color.FromArgb(21,22,21) : Dark ? Color.FromArgb(42,42,42) : NavyDark ? Color.FromArgb(22,22,27) : Color.FromArgb(33,33,47),
            Tactical ? Color.FromArgb(21,22,21) : Dark ? Color.FromArgb(42,42,42) : NavyDark ? Color.FromArgb(22,22,27) : Color.FromArgb(22,22,26),0f))
            e.Graphics.FillRectangle(gradient,ClientRectangle);
        if (Tactical) Surface.Scanlines(e.Graphics,ClientRectangle);
    }
}
class SettingsTile : Panel {
    readonly bool Tactical, Dark, NavyDark;
    readonly bool Standalone;
    public SettingsTile(bool tactical,bool dark,bool navyDark,bool standalone = false) {
        Tactical = tactical;
        Dark = dark;
        NavyDark = navyDark;
        Standalone = standalone;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
    bool pointerInside;
    internal bool Highlighted { get { return !Standalone && (pointerInside || ContainsFocus); } }

    public void TrackInteraction(Control control) {
        control.MouseEnter += delegate { UpdatePointer(); };
        control.MouseLeave += delegate { UpdatePointer(); };
        if (control.TabStop) {
            control.GotFocus += delegate { Invalidate(true); };
            control.LostFocus += delegate { Invalidate(true); };
        }
        foreach (Control child in control.Controls) TrackInteraction(child);
    }

    void UpdatePointer() {
        bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (inside == pointerInside) return;
        pointerInside = inside;
        Invalidate(true);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        if (Width < 1 || Height < 1) return;
        if (!Tactical && !Dark && !NavyDark) { NavyVisual.Paint(this,e.Graphics,Standalone ? 1 : 2,Standalone ? 17 : 9,Highlighted); return; }
        using (var gradient = new LinearGradientBrush(ClientRectangle,
            Tactical ? Color.FromArgb(28,30,28) : Dark ? Color.FromArgb(34,34,34) : NavyDark ? Color.FromArgb(29,29,34) : Color.FromArgb(39,39,53),
            Tactical ? Color.FromArgb(28,30,28) : Dark ? Color.FromArgb(34,34,34) : NavyDark ? Color.FromArgb(29,29,34) : Color.FromArgb(29,29,33),0f))
            e.Graphics.FillRectangle(gradient,ClientRectangle);
        if (Highlighted) using (var tint = new SolidBrush(Color.FromArgb(15,Color.White)))
            e.Graphics.FillRectangle(tint,ClientRectangle);
        if (Tactical) Surface.Scanlines(e.Graphics,ClientRectangle);
    }
}
sealed class DownloadMeter : Control {
    public double Fraction;
    public DownloadMeter() {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.None;
    }

    protected override void OnPaint(PaintEventArgs e) {
        int pixels = Fraction <= 0 ? 0 : Math.Max(1,(int)Math.Round(Math.Min(1,Fraction) * Width));
        using (var ink = new SolidBrush(ForeColor))
            e.Graphics.FillRectangle(ink,0,0,pixels,Height);
    }
}
class ScrollHost : Panel {
    readonly ContentPanel Viewport;
    readonly ScrollTrack Track;
    public ScrollHost(ContentPanel viewport,bool tactical,string scrollLabel) {
        Viewport = viewport;
        BackColor = tactical ? Color.FromArgb(10,12,10) : Color.FromArgb(11,11,17);
        Track = new ScrollTrack(viewport,tactical) { AccessibleName = scrollLabel };
        Controls.Add(viewport);
        Controls.Add(Track);
        Track.BringToFront();
        viewport.ScrollPositionChanged += delegate { RefreshTrack(); };
        Resize += delegate { RefreshTrack(); };
        RefreshTrack();
    }

    public void RefreshTrack() {
        if (IsDisposed || Track.IsDisposed || Viewport.IsDisposed) return;
        bool scrolling = Viewport.ScrollRange > 0;
        int gutter = scrolling ? SystemInformation.VerticalScrollBarWidth : 0;
        int contentWidth = Math.Max(0,ClientSize.Width - gutter);
        Viewport.SetBounds(0,0,contentWidth,ClientSize.Height);
        if (scrolling) Track.SetBounds(contentWidth,0,gutter,ClientSize.Height);
        Track.Visible = scrolling;
        Track.Invalidate();
    }

    sealed class ScrollTrack : Control {
        readonly ContentPanel Viewport;
        readonly Color Rail, Thumb;
        readonly bool Tactical;
        int GrabOffset;
        public ScrollTrack(ContentPanel viewport,bool tactical) {
            Viewport = viewport;
            Tactical = tactical;
            Rail = tactical ? Color.FromArgb(10,12,10) : Color.FromArgb(11,11,17);
            Thumb = tactical ? Color.FromArgb(30,32,29) : Color.FromArgb(44,44,59);
            DoubleBuffered = true;
            TabStop = false;
            AccessibleRole = AccessibleRole.ScrollBar;
        }
        int ScrollRange { get { return Viewport.ScrollRange; } }
        int Travel { get { return Math.Max(0,Height - ThumbHeight - 12); } }
        int ThumbHeight { get {
            int page = Viewport.ClientSize.Height;
            return Math.Min(Math.Max(0,Height-12),Math.Max(30,(Height-12)*page/Math.Max(1,page+ScrollRange)));
        } }
        int ThumbTop { get { return 6 + (int)((long)Travel * Viewport.ScrollOffset / Math.Max(1,ScrollRange)); } }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Rail);
            if (ThumbHeight < 2 || Width < 8) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Surface.Outline(new Rectangle(1,ThumbTop,Math.Min(10,Width-2),ThumbHeight),Tactical ? 0 : 5))
            using (var brush = new SolidBrush(Capture ? ControlPaint.Light(Thumb,.18f) : Thumb))
                e.Graphics.FillPath(brush,path);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Travel == 0) return;
            GrabOffset = e.Y >= ThumbTop && e.Y <= ThumbTop + ThumbHeight ? e.Y - ThumbTop : ThumbHeight/2;
            Capture = true;
            DragTo(e.Y);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (Capture) DragTo(e.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) Capture = false;
            Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);
            Viewport.ScrollWheel(e.Delta);
        }
        void DragTo(int y) {
            int offset = (int)((long)(y - GrabOffset - 6)*ScrollRange / Math.Max(1,Travel));
            Viewport.ScrollTo(offset);
        }
    }
}
class ContentPanel : Panel {
    readonly bool Tactical, Dark, NavyDark;
    readonly bool ReduceMotion;
    readonly Timer WheelAnimation;
    Control Content;
    double WheelTarget;
    public event EventHandler ScrollPositionChanged;

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);

    protected override CreateParams CreateParams {
        get {
            var parameters = base.CreateParams;
            const int Composited = 0x02000000;
            parameters.ExStyle |= Composited;
            return parameters;
        }
    }

    public ContentPanel(bool tactical,bool dark,bool navyDark,bool reduceMotion) {
        Tactical = tactical;
        Dark = dark;
        NavyDark = navyDark;
        ReduceMotion = reduceMotion;
        DoubleBuffered = true;
        ResizeRedraw = true;
        WheelAnimation = new Timer { Interval = 15 };
        WheelAnimation.Tick += delegate { AdvanceWheel(); };
    }

    public int ScrollRange { get { return Content == null ? 0 : Math.Max(0,Content.Height - ClientSize.Height); } }
    public int ScrollOffset { get { return Content == null ? 0 : -Content.Top; } }

    public void SetContent(Control content) {
        Content = content;
        Controls.Add(content);
        TrackKeyboardFocus(content);
    }

    void TrackKeyboardFocus(Control control) {
        control.Enter += delegate { RevealKeyboardFocus(control); };
        control.ControlAdded += delegate(object sender,ControlEventArgs e) { TrackKeyboardFocus(e.Control); };
        foreach (Control child in control.Controls) TrackKeyboardFocus(child);
    }
    void RevealKeyboardFocus(Control child) {
        if (!child.TabStop || !child.CanFocus) return;
        Point position = PointToClient(child.PointToScreen(Point.Empty));
        if (position.Y < 0) ScrollTo(ScrollOffset + position.Y);
        else if (position.Y + child.Height > ClientSize.Height)
            ScrollTo(ScrollOffset + position.Y + child.Height - ClientSize.Height);
    }

    public void ClampScrollOffset() {
        if (ScrollOffset > ScrollRange) ScrollTo(ScrollRange);
    }
    protected override void OnMouseWheel(MouseEventArgs e) {
        if (ScrollRange == 0 || SystemInformation.MouseWheelScrollLines == 0) {
            base.OnMouseWheel(e);
            return;
        }
        var handled = e as HandledMouseEventArgs;
        if (handled != null) handled.Handled = true;
        ScrollWheel(e.Delta);
    }

    internal void ScrollWheel(int delta) {
        int lines = SystemInformation.MouseWheelScrollLines;
        if (lines == 0 || ScrollRange == 0) return;
        double distance = delta / 120d * (lines < 0 ? ClientSize.Height : 36d * lines);
        // Drop the old directional backlog when the user reverses the wheel.
        bool reversing = WheelAnimation.Enabled && Math.Sign(WheelTarget-ScrollOffset)==Math.Sign(distance);
        double start = WheelAnimation.Enabled && !reversing ? WheelTarget : ScrollOffset;
        WheelTarget = Math.Max(0,Math.Min(ScrollRange,start - distance));
        if (ReduceMotion) ScrollTo((int)Math.Round(WheelTarget));
        else { AdvanceWheel(); if(Math.Abs(WheelTarget-ScrollOffset)>2)WheelAnimation.Start(); }
    }

    void AdvanceWheel() {
        int end = (int)Math.Round(Math.Min(ScrollRange,WheelTarget));
        int current = ScrollOffset;
        int remaining = end - current;
        if (Math.Abs(remaining) <= 2) {
            WheelAnimation.Stop();
            ApplyScrollOffset(end);
        } else {
            ApplyScrollOffset(current + Math.Sign(remaining) * (int)Math.Ceiling(Math.Abs(remaining) * .55));
        }
    }

    internal void ScrollTo(int offset) {
        WheelAnimation.Stop();
        ApplyScrollOffset(Math.Max(0,Math.Min(ScrollRange,offset)));
    }

    void ApplyScrollOffset(int offset) {
        if (Content == null || ScrollOffset == offset) return;
        if (Content.IsHandleCreated) {
            const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivate = 0x0010, NoCopyBits = 0x0100;
            SetWindowPos(Content.Handle,IntPtr.Zero,0,-offset,0,0,NoSize | NoZOrder | NoActivate | NoCopyBits);
        } else Content.Top = -offset;
        Invalidate(true);
        var changed = ScrollPositionChanged;
        if (changed != null) changed(this,EventArgs.Empty);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) WheelAnimation.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        if (Width < 1 || Height < 1) return;
        if (!Tactical && !Dark && !NavyDark) { NavyVisual.Paint(this,e.Graphics,0); return; }
        using (var gradient = new LinearGradientBrush(ClientRectangle,
            Tactical ? Color.FromArgb(10,12,10) : Dark ? Color.FromArgb(26,26,26) : NavyDark ? Color.FromArgb(10,10,15) : Color.FromArgb(26,26,46),
            Tactical ? Color.FromArgb(10,12,10) : Dark ? Color.FromArgb(26,26,26) : NavyDark ? Color.FromArgb(10,10,15) : Color.FromArgb(7,7,12),24f))
            e.Graphics.FillRectangle(gradient,ClientRectangle);
        if (Tactical) Surface.Scanlines(e.Graphics,ClientRectangle);
    }
}
class WallpaperPanel : Panel {
    static readonly Bitmap HomeWallpaper = LoadArtwork("HomeWallpaper.jpg");
    Bitmap artwork;
    public bool Showcase, HubBackdrop;
    Bitmap scaledWallpaper;
    Size renderedViewport;

    public WallpaperPanel(Bitmap cover = null) {
        artwork = cover ?? HomeWallpaper;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    public void SetArtwork(Bitmap cover) {
        var next = cover ?? HomeWallpaper;
        if (ReferenceEquals(next,artwork)) return;
        artwork = next;
        if (scaledWallpaper != null) scaledWallpaper.Dispose();
        scaledWallpaper = null;
        Invalidate(true);
    }

    internal static Bitmap LoadArtwork(string resource) {
        using (var stream = LauncherContent.Open(resource))
        using (var image = Image.FromStream(stream)) return new Bitmap(image);
    }

    internal static Bitmap LoadOptionalArtwork(string resource) {
        using (var stream = LauncherContent.Open(resource)) {
            if (stream == null) return null;
            using (var image = Image.FromStream(stream)) return new Bitmap(image);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) {
        if (Width < 1 || Height < 1) return;
        if (scaledWallpaper == null || renderedViewport != ClientSize) {
            if (scaledWallpaper != null) scaledWallpaper.Dispose();
            renderedViewport = ClientSize;
            scaledWallpaper = RenderWallpaper(renderedViewport);
        }
        e.Graphics.DrawImageUnscaled(scaledWallpaper,0,0);
    }
    Bitmap RenderWallpaper(Size viewport) {
        var bitmap = new Bitmap(viewport.Width,viewport.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(bitmap)) {
            float scale = Math.Max((float)viewport.Width / artwork.Width,(float)viewport.Height / artwork.Height);
            float width = artwork.Width * scale, height = artwork.Height * scale;
            var destination = Rectangle.Round(new RectangleF((viewport.Width-width)/2,(viewport.Height-height)/2,width,height));
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(artwork,destination);
            if (Showcase) {
                var backdrop = new Rectangle(Point.Empty,viewport);
                using (var fade = new LinearGradientBrush(backdrop,Color.FromArgb(245,7,8,7),Color.Transparent,0f)) {
                    fade.InterpolationColors = new ColorBlend {
                        Colors = new[] {Color.FromArgb(245,7,8,7),Color.FromArgb(HubBackdrop ? 224 : 204,7,8,7),
                            HubBackdrop ? Color.FromArgb(119,7,8,7) : Color.Transparent},
                        Positions = new[] {0f,HubBackdrop ? .60f : .35f,1f}
                    };
                    graphics.FillRectangle(fade,backdrop);
                }
            }
            var bounds = new Rectangle(Point.Empty,viewport);
            using (var shade = new LinearGradientBrush(bounds,Color.Transparent,Color.FromArgb(229,7,8,7),90f)) {
                shade.InterpolationColors = new ColorBlend {
                    Colors = new[] { Color.Transparent, Color.Transparent, Color.FromArgb(229,7,8,7) },
                    Positions = new[] { 0f,.53f,1f }
                };
                graphics.FillRectangle(shade,bounds);
            }
        }
        return bitmap;
    }

    protected override void Dispose(bool disposing) {
        if (disposing && scaledWallpaper != null) scaledWallpaper.Dispose();
        base.Dispose(disposing);
    }
}
sealed class WindowWordmark : Label {
    static readonly Font TacticalFont = new Font("Consolas",10,FontStyle.Regular,GraphicsUnit.Pixel);
    static readonly Font StandardFont = new Font("Segoe UI",11,FontStyle.Regular,GraphicsUnit.Pixel);
    public Func<Color[]> Palette;
    public Func<bool> IsTactical;

    protected override void OnPaint(PaintEventArgs e) {
        bool tactical = IsTactical();
        Color[] palette = Palette();
        int x = tactical ? 36 : 10;
        if (tactical) {
            int y = (Height - 8) / 2;
            using (var marker = new SolidBrush(palette[1]))
                e.Graphics.FillPolygon(marker,new[] { new Point(18,y), new Point(26,y), new Point(26,y+8) });
        }

        Font font = tactical ? TacticalFont : StandardFont;
        const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        foreach (char letter in Text) {
            string glyph = letter.ToString();
            TextRenderer.DrawText(e.Graphics,glyph,font,new Rectangle(x,0,24,Height),palette[0],measure | TextFormatFlags.VerticalCenter);
            x += TextRenderer.MeasureText(glyph,font,Size.Empty,measure).Width + 2;
        }
    }
}
static class TacticalFonts {
    static readonly System.Drawing.Text.PrivateFontCollection Collection = new System.Drawing.Text.PrivateFontCollection();
    static readonly Dictionary<int,Font> Fonts = new Dictionary<int,Font>();

    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr data,uint size,IntPtr reserved,ref uint count);

    static TacticalFonts() {
        foreach (string resource in new [] {"Rajdhani.Regular.ttf","Rajdhani.Bold.ttf"}) {
            using (var stream = typeof(TacticalFonts).Assembly.GetManifestResourceStream(resource))
            using (var bytes = new MemoryStream()) {
                stream.CopyTo(bytes);
                byte[] buffer = bytes.ToArray();
                // GDI+ reads the font buffer for the life of the private font collection.
                IntPtr native = Marshal.AllocHGlobal(buffer.Length);
                Marshal.Copy(buffer,0,native,buffer.Length);
                Collection.AddMemoryFont(native,buffer.Length);
                uint registered = 0;
                AddFontMemResourceEx(native,(uint)buffer.Length,IntPtr.Zero,ref registered);
            }
        }
    }
    public static Font Get(int size,bool bold) {
        int key = size*2 + (bold ? 1 : 0);
        Font font;
        if (Fonts.TryGetValue(key,out font)) return font;
        var family = Collection.Families[0];
        font = new Font(family,size,bold && family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);
        Fonts.Add(key,font);
        return font;
    }
}

static class Surface {
    public static Color Blend(Color from,Color to,float amount) {
        return Color.FromArgb((int)Math.Round(from.R+(to.R-from.R)*amount),
            (int)Math.Round(from.G+(to.G-from.G)*amount),
            (int)Math.Round(from.B+(to.B-from.B)*amount));
    }
    public static void Scanlines(Graphics graphics,Rectangle bounds) {
        using (var line = new Pen(Color.FromArgb(12,Color.Black))) {
            for (int y=bounds.Top; y<bounds.Bottom; y+=3)
                graphics.DrawLine(line,bounds.Left,y,bounds.Right,y);
        }
    }
    public static GraphicsPath Outline(Rectangle bounds,int radius,bool tactical = false) {
        var path = new GraphicsPath();
        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width,bounds.Height));
        if (diameter < 2) { path.AddRectangle(bounds); return path; }
        if (tactical) {
            int cut = Math.Min(12,diameter/2);
            path.AddPolygon(new [] {
                new Point(bounds.Left,bounds.Top), new Point(bounds.Right-cut,bounds.Top),
                new Point(bounds.Right,bounds.Top+cut), new Point(bounds.Right,bounds.Bottom),
                new Point(bounds.Left+cut,bounds.Bottom), new Point(bounds.Left,bounds.Bottom-cut)
            });
            return path;
        }
        path.AddArc(bounds.Left,bounds.Top,diameter,diameter,180,90);
        path.AddArc(bounds.Right-diameter,bounds.Top,diameter,diameter,270,90);
        path.AddArc(bounds.Right-diameter,bounds.Bottom-diameter,diameter,diameter,0,90);
        path.AddArc(bounds.Left,bounds.Bottom-diameter,diameter,diameter,90,90);
        path.CloseFigure();
        return path;
    }
    public static void Decorate(Control control,int radius,Color border,bool tactical = false,Func<bool> dynamicTactical = null,Func<bool> highlighted = null) {
        control.Resize += delegate { control.Invalidate(); };
        control.Paint += delegate(object sender,PaintEventArgs e) {
            if (control.Width < 2 || control.Height < 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Outline(new Rectangle(0,0,control.Width-1,control.Height-1),radius,dynamicTactical == null ? tactical : dynamicTactical()))
            using (var pen = new Pen(highlighted != null && highlighted() ? Blend(border,Color.White,.10f) : border)) e.Graphics.DrawPath(pen,path);
        };
        control.SizeChanged += delegate {
            if (control.Width < 2 || control.Height < 2) return;
            using (var shape = Outline(control.ClientRectangle,radius,dynamicTactical == null ? tactical : dynamicTactical())) {
                var previous = control.Region;
                control.Region = new Region(shape);
                if (previous != null) previous.Dispose();
            }
        };
    }
}
static class SidebarIcons {
    public static void Draw(Graphics graphics,string icon,Rectangle box,Color color) {
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        const float side = 22f;
        graphics.TranslateTransform(box.Left + (box.Width-side)/2,box.Top + (box.Height-side)/2);
        graphics.ScaleTransform(side/24f,side/24f);
        using (var pen = new Pen(color,1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
            switch (icon) {
                case "Launch":
                    using (var outline = new GraphicsPath()) {
                        outline.AddLines(new [] { new PointF(3,11),new PointF(12,4),new PointF(21,11),new PointF(21,20) });
                        outline.AddBezier(21,20,21,21.1f,20.1f,22,19,22);
                        outline.AddLines(new [] {new PointF(19,22),new PointF(15,22),new PointF(15,16),new PointF(9,16),new PointF(9,22),new PointF(5,22)});
                        outline.AddBezier(5,22,3.9f,22,3,21.1f,3,20);
                        outline.CloseFigure();
                        graphics.DrawPath(pen,outline);
                    }
                    break;
                case "Library":
                    for (int y = 5; y <= 14; y += 9)
                        for (int x = 5; x <= 14; x += 9)
                            graphics.DrawRectangle(pen,x,y,5,5);
                    break;
                case "Servers":
                    graphics.DrawRectangle(pen,4,4,16,6);
                    graphics.DrawRectangle(pen,4,14,16,6);
                    graphics.DrawLine(pen,7,7,8,7);
                    graphics.DrawLine(pen,7,17,8,17);
                    graphics.DrawLine(pen,11,7,16,7);
                    graphics.DrawLine(pen,11,17,16,17);
                    break;
                case "Mods":
                    graphics.DrawPolygon(pen,new[] {new Point(12,3),new Point(20,7),new Point(20,17),
                        new Point(12,21),new Point(4,17),new Point(4,7)});
                    graphics.DrawLines(pen,new[] {new Point(4,7),new Point(12,11),new Point(20,7)});
                    graphics.DrawLine(pen,12,11,12,21);
                    break;
                case "Discord":
                    graphics.DrawPolygon(pen,new[] {new Point(4,5),new Point(20,5),new Point(20,16),
                        new Point(10,16),new Point(6,20),new Point(6,16),new Point(4,16)});
                    using (var dots = new SolidBrush(pen.Color)) {
                        graphics.FillEllipse(dots,8,9,2,2);
                        graphics.FillEllipse(dots,14,9,2,2);
                    }
                    break;
                case "Friends":
                    graphics.DrawEllipse(pen,5,5,6,6);
                    graphics.DrawEllipse(pen,13,5,6,6);
                    graphics.DrawBezier(pen,2,20,2,13.3f,14,13.3f,14,20);
                    graphics.DrawBezier(pen,14,15,17.2f,14.1f,22,15.7f,22,20);
                    break;
                case "Install":
                    graphics.DrawLines(pen,new [] {new PointF(8,12),new PointF(12,16),new PointF(16,12)});
                    graphics.DrawLine(pen,12,4,12,16);
                    graphics.DrawLine(pen,5,20,19,20);
                    break;
                case "Settings":
                    var teeth = new PointF[32];
                    for (int index=0; index<teeth.Length; index++) {
                        double angle = (index + .5) * Math.PI / 16;
                        float radius = index % 4 == 0 || index % 4 == 3 ? 8f : 10.2f;
                        teeth[index] = new PointF(12 + radius*(float)Math.Cos(angle),12 + radius*(float)Math.Sin(angle));
                    }
                    graphics.DrawPolygon(pen,teeth);
                    graphics.DrawEllipse(pen,9,9,6,6);
                    break;
                case "Help":
                    graphics.DrawEllipse(pen,3,3,18,18);
                    graphics.DrawBezier(pen,9.5f,9.5f,9.5f,6.2f,14.5f,6.2f,14.5f,9.5f);
                    graphics.DrawBezier(pen,14.5f,9.5f,14.5f,11.6f,12,11.5f,12,13.5f);
                    graphics.DrawLine(pen,12,17,12.02f,17);
                    break;
            }
        }
        graphics.Restore(state);
    }
}
class LauncherButton : Button {
    public int? LabelInset { get; set; }
    public bool Primary, Navigation, IconOnly, Dropdown, Tactical, Destructive, ReduceMotion, Chamfer, Segmented, UppercaseLabel, ArtworkCaption;
    public string Glyph;
    public Color AccentEnd;
    bool hover;
    float hoverAmount;
    Timer hoverTimer;

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHover(true); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHover(false); }

    void SetHover(bool inside) {
        hover = inside;
        if (ReduceMotion) {
            if (hoverTimer != null) hoverTimer.Stop();
            hoverAmount = 0;
            Invalidate();
            return;
        }
        if (hoverTimer == null) {
            hoverTimer = new Timer { Interval = 15 };
            hoverTimer.Tick += delegate {
                hoverAmount = hover ? Math.Min(1,hoverAmount+.18f) : Math.Max(0,hoverAmount-.18f);
                Invalidate();
                if (hoverAmount == 0 || hoverAmount == 1) hoverTimer.Stop();
            };
        }
        hoverTimer.Start();
    }

    protected override void Dispose(bool disposing) {
        if (disposing && hoverTimer != null) hoverTimer.Dispose();
        base.Dispose(disposing);
    }
    public override Size GetPreferredSize(Size proposedSize) {
        Size preferred = base.GetPreferredSize(proposedSize);
        if (!UppercaseLabel || !AutoSize) return preferred;
        int textWidth = TextRenderer.MeasureText(Text.ToUpperInvariant(),Font).Width + 28;
        return new Size(Math.Max(preferred.Width,textWidth),preferred.Height);
    }
    protected override void OnPaint(PaintEventArgs e) {
        if (Width < 3 || Height < 5) return;
        if (Parent == null) e.Graphics.Clear(BackColor);
        else {
            var frame = e.Graphics.Save();
            e.Graphics.TranslateTransform(-Left,-Top);
            InvokePaintBackground(Parent,new PaintEventArgs(e.Graphics,Bounds));
            e.Graphics.Restore(frame);
        }
        if (ArtworkCaption) {
            var captionFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var textArea = Rectangle.Inflate(ClientRectangle,-2,0);
            var shadow = textArea;
            shadow.Offset(1,1);
            TextRenderer.DrawText(e.Graphics,Text,Font,shadow,Color.Black,captionFlags);
            TextRenderer.DrawText(e.Graphics,Text,Font,textArea,ForeColor,captionFlags);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,textArea);
            return;
        }
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = Segmented ? new Rectangle(0,0,Width-1,Height-1) : new Rectangle(1,2,Width-3,Height-5);
        float highlight = ReduceMotion ? (hover ? 1f : 0f) : hoverAmount;
        Control backgroundOwner = Parent;
        while (backgroundOwner != null && backgroundOwner.BackColor.A == 0) backgroundOwner = backgroundOwner.Parent;
        Color background = backgroundOwner == null ? BackColor : backgroundOwner.BackColor;
        Color fill = Navigation ? background : BackColor;
        Color end = fill;
        if (Primary) {
            fill = Navigation ? Surface.Blend(background,BackColor,Tactical ? .16f : .22f) : BackColor;
            end = Navigation ? Surface.Blend(background,BackColor,.08f) : AccentEnd;
        }
        fill = Surface.Blend(fill,Color.White,.12f*highlight);
        end = Surface.Blend(end,Color.White,.12f*highlight);
        int radius = Tactical ? (Chamfer ? 10 : 2) : Segmented ? 7 : Navigation ? 9 : Primary ? 12 : 8;
        Color borderColor = Destructive ? (Tactical ? Color.FromArgb(140,50,58) : Color.FromArgb(147,67,81)) :
            Primary && Navigation ? Surface.Blend(background,BackColor,.40f) :
            Primary ? ControlPaint.Light(fill,.20f) : Tactical ? Color.FromArgb(71,73,68) : Color.FromArgb(66,66,84);
        using (var shape = Surface.Outline(bounds,radius,Tactical && Chamfer))
        using (var brush = new LinearGradientBrush(bounds,fill,end,45f))
        using (var border = new Pen(borderColor)) {
            if (Primary || highlight > 0 || !Navigation && !Segmented) e.Graphics.FillPath(brush,shape);
            if (!Segmented && (!Navigation || Primary || highlight > 0)) e.Graphics.DrawPath(border,shape);
        }
        var textBounds = Rectangle.Inflate(bounds,-(LabelInset ?? (Segmented ? 2 : Width < 70 && !Navigation ? 5 : 12)),0);
        if (Navigation && !String.IsNullOrEmpty(Glyph)) {
            if (Primary) using (var marker = new SolidBrush(BackColor))
                e.Graphics.FillRectangle(marker,2,bounds.Top + 8,3,bounds.Height - 16);
            var iconBounds = IconOnly ? bounds : new Rectangle(textBounds.Left,textBounds.Top,24,textBounds.Height);
            SidebarIcons.Draw(e.Graphics,Glyph,iconBounds,Primary ? Color.White :
                (Tactical ? Color.FromArgb(155,161,135) : Color.FromArgb(138,138,154)));
            textBounds.X += 30;
            textBounds.Width -= 30;
        }
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        if (Dropdown) {
            textBounds.Width -= 21;
            int right = bounds.Right - 15, center = bounds.Top + bounds.Height / 2;
            using (var pen = new Pen(Tactical ? Color.FromArgb(149,156,130) : Color.FromArgb(174,171,201),1.3f))
                e.Graphics.DrawLines(pen,new [] { new Point(right-4,center-2),new Point(right,center+2),
                    new Point(right+4,center-2) });
        }
        flags |= Navigation || Dropdown ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
        string visibleLabel = UppercaseLabel ? Text.ToUpperInvariant() : Text;
        Color textColor = Navigation && (Primary || highlight > 0) ? Color.White : ForeColor;
        if (!Enabled) textColor = Surface.Blend(textColor,fill,.48f);
        if (!IconOnly) TextRenderer.DrawText(e.Graphics,visibleLabel,Font,textBounds,textColor,flags);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(bounds,-5,-5));
    }
}
