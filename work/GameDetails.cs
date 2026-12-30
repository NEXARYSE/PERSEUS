using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    CatalogGame ModGame, DetailGame;
    Panel SidebarGames;
    static readonly string[] CatalogModGames = {"cod1","coduo","halo2","cod2","cod4","waw","mw2","bfbc2","bo1","mw3","bo2","ghosts","aw","bo3","iw","mwr","mw2r","bf3","bf4","bf1","bfv","swbf2","tf2","cw","ww2","bo4","hmw"};

    string ModsFolder(CatalogGame game) {
        string pluto = game.Id == "waw" ? "t4" : game.Id == "bo1" ? "t5" : game.Id == "bo2" ? "t6" : game.Id == "mw3" ? "iw5" : null;
        return pluto == null ? Path.Combine(CatalogFolder(game),"mods")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Plutonium","storage",pluto,"mods");
    }

    void OpenGamePage(CatalogGame game) {
        DetailGame = game;
        Page = "Game";
        ShowPage();
    }

    void UpdateInstalledShortcuts() {
        if (SidebarGames == null) return;
        foreach (Control child in SidebarGames.Controls.Cast<Control>().ToArray()) child.Dispose();
        var games = LauncherCatalog.Where(CatalogReady).Take(Math.Max(0,(Sidebar.Height-417-SidebarCredit.Height)/45)).ToArray();
        SidebarGames.Height = games.Length*45;
        for (int i=0;i<games.Length;i++) {
            var game = games[i];
            var row = new Panel { Height = 45, Dock = DockStyle.Top,
                BackColor = Page == "Game" && DetailGame == game ? TileColor : Card, Cursor = Cursors.Hand,
                AccessibleName = game.Title };
            var icon = new PictureBox { Location = new Point(4,5), Size = new Size(36,35), Image = game.BattleCat || game.Id == "bf3" || game.Id == "bf4" || game.Id == "bf1" || game.Id == "bfv" || game.Id == "swbf2" ? game.SidebarIcon : game.Cover,
                SizeMode = PictureBoxSizeMode.Zoom, Cursor = Cursors.Hand };
            var title = Copy(game.Title,9,Ink,true);
            title.Location = new Point(47,12);
            title.Visible = !CompactSidebar;
            title.BackColor = Color.Transparent;
            EventHandler open = delegate { OpenGamePage(game); };
            row.Click += open;
            icon.Click += open;
            title.Click += open;
            NavigationHints.SetToolTip(icon,game.Title);
            row.Controls.AddRange(new Control[] {icon,title});
            SidebarGames.Controls.Add(row);
            row.BringToFront();
        }
    }

    void ShowGamePage() {
        var game = DetailGame;
        if (game == null) { ShowLibrary(); return; }
        var hero = new WallpaperPanel(game.Hero) { Height = 286, Showcase = true, Margin = new Padding(0,0,0,18) };
        var logo = new PictureBox { Image = game.Logo, AccessibleName = game.Title, SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent, Location = new Point(27,108), Size = new Size(365,115) };
        var badge = Copy(String.Join(" / ",game.Clients),9,Ink,true);
        badge.BackColor = TileColor;
        badge.Padding = new Padding(9,4,9,4);
        badge.Location = new Point(27,234);
        badge.Visible = game.Clients.Length > 0;
        hero.Controls.AddRange(new Control[] {logo,badge});
        Pages.Controls.Add(hero);

        var launch=Action(CatalogReady(game) ? "Play" : "Setup",delegate { CatalogActivate(game); },true);
        if(game.ComingSoon)UpdateCatalogAction(launch,game);
        var actions = Row(launch,
            Action("Back to Library",delegate { Page = "Library"; ShowPage(); }));
        actions.Margin = new Padding(0,0,0,12);
        Pages.Controls.Add(actions);
        if(game.Id=="mw2023") {
            Pages.Controls.Add(Row(Action("Required LAN setup: Radmin VPN",delegate { ShowMwiiiNetworkingSetup(); })));
            Pages.Controls.Add(Row(Action("Link existing MWIII folder",delegate { LinkExistingMwiii(game); }),
                Action("Manage installation",delegate { ShowMwiiiArchiveSetup(game); })));
        }
        if(game.Id=="tf2") {
            var update=Row(Action("Update / repair Northstar",delegate{StartCatalogDownload(game,CatalogFolder(game),new string[0],true);}));
            update.Enabled=!Offline && CatalogDownload==null && Directory.Exists(CatalogFolder(game));Pages.Controls.Add(update);
        }
        if(game.CommunityNative) {
            var update=Row(Action("Update / repair "+CommunityClientInstaller.Get(game.Id).Name,delegate{StartCatalogDownload(game,CatalogFolder(game),new string[0],true);}));
            update.Enabled=!Offline && CatalogDownload==null && Directory.Exists(CatalogFolder(game));Pages.Controls.Add(update);
        }
        var routes = new Panel { Height = 68, Margin = new Padding(0,3,0,20) };
        var server = Action(game.Id=="swbf2" ? "KYBER servers" : game.BattleCat ? "BattleCat servers" : game.Id == "bfv" ? "TONGA servers" : game.Id == "bf1" ? "MARNE servers" : game.Id == "bf4" ? "Warsaw servers" : game.Id == "bf3" ? "VU servers" : "Servers",delegate {
            ServerGame = game; Page = "Servers"; ShowPage();
        });
        var mods = game.BattleCat ? BattleCatDiscordButton() : Action("Mods",delegate { ModGame = game; Page = "Mods"; ShowPage(); });
        server.Enabled = HasServerList(game);
        mods.Enabled = game.BattleCat ? !Offline : CatalogModGames.Contains(game.Id);
        server.AutoSize = mods.AutoSize = false;
        routes.Controls.AddRange(new Control[] {server,mods});
        routes.Resize += delegate {
            int width = Math.Max(100,(routes.Width-14)/2);
            server.SetBounds(0,0,width,65);
            mods.SetBounds(width+14,0,width,65);
        };
        Pages.Controls.Add(routes);
        if (ManagedCod(game)) {
            var prerequisites = Copy(CodPrerequisites(game.Id),10,Muted);
            prerequisites.MaximumSize = new Size(900,0);
            prerequisites.Margin = new Padding(0,0,0,18);
            Pages.Controls.Add(prerequisites);
            var repair = Row(Action("Repair client",delegate { StartCatalogDownload(game,CatalogFolder(game),new string[0],true); }));
            repair.Enabled = !Offline && CatalogDownload == null && Directory.Exists(CatalogFolder(game));
            Pages.Controls.Add(repair);
        }

        var content = new Panel { Height = 240, Margin = Padding.Empty };
        var details = new SettingsTile(Tactical,Dark,NavyDark,true) { BackColor = Card, Height = 237 };
        var detailTitle = PageHeading(game.Title);
        detailTitle.Location = new Point(19,15);
        detailTitle.BackColor = Color.Transparent;
        var description = Copy(FeaturedDescription(game),10,Muted);
        description.BackColor = Color.Transparent;
        description.AutoSize = false;
        description.SetBounds(22,67,185,115);
        description.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Surface.Decorate(details,Tactical ? 3 : 12,BorderColor);
        details.Controls.AddRange(new Control[] {detailTitle,description});

        var tools = new SettingsTile(Tactical,Dark,NavyDark,true) { BackColor = Card, Size = new Size(284,237) };
        Surface.Decorate(tools,Tactical ? 3 : 12,BorderColor);
        string folder = game.ColdWar ? (SteamInstallFolder ?? (String.IsNullOrWhiteSpace(Data.Target)
            ? null : Path.GetDirectoryName(Data.Target))) : CatalogFolder(game);
        bool managed = game.DirectDownload && Directory.Exists(folder) && BlackOpsIIInstaller.IsInstalled(folder,"base");
        Button[] buttons = {
            Action("Browse local files",delegate { if (Directory.Exists(folder)) OpenTarget(folder); }),
            Action(game.BattleCat ? "Repair client" : "Verify files",delegate {
                if (game.BattleCat) { StartCatalogDownload(game,folder,new string[0],true); return; }
                var components = BlackOpsIIInstaller.GetComponents(game.Id).Where(component => BlackOpsIIInstaller.IsInstalled(folder,component.Id))
                    .Select(component => component.Id).ToArray();
                StartCatalogDownload(game,folder,components);
            }),
            Action("Manage Install",delegate {
                if (game.DirectDownload && CatalogReady(game) && !Offline) ShowCatalogInstallOptions(game);
                else ShowCatalogSetup(game);
            }),
            Action("Settings",delegate { Page = "Settings"; ShowPage(); })
        };
        buttons[0].Enabled = Directory.Exists(folder);
        buttons[1].Enabled = (game.BattleCat ? CatalogReady(game) : managed) && !Offline && CatalogDownload == null;
        if(game.ComingSoon)for(int i=0;i<3;i++)buttons[i].Enabled=false;
        for (int i=0;i<buttons.Length;i++) {
            buttons[i].AutoSize = false;
            buttons[i].SetBounds(14,13+i*53,256,43);
        }
        tools.Controls.AddRange(buttons);
        content.Controls.AddRange(new Control[] {details,tools});
        content.Resize += delegate {
            tools.Left = content.Width-tools.Width;
            details.Width = Math.Max(200,tools.Left-14);
            description.Width = Math.Max(170,details.Width-44);
        };
        Pages.Controls.Add(content);
    }

}
