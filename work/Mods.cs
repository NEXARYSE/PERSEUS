using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    readonly SemaphoreSlim ModImageSlots = new SemaphoreSlim(4);
    int ModTab;

    void ShowMods() {
        var heading = PageHeading("Mods");
        heading.Tag = "SettingsHeading";
        heading.AutoSize = false;
        heading.Height = 36;
        heading.Paint += delegate(object sender,PaintEventArgs e) {
            int offset = TextRenderer.MeasureText(heading.Text,heading.Font).Width + 15;
            using (var pen = new Pen(BorderColor)) e.Graphics.DrawLine(pen,offset,18,heading.Width,18);
        };
        Pages.Controls.Add(heading);
        Pages.Controls.Add(Copy("Browse and manage maps and mods.",10,Muted));
        var games = LauncherCatalog.Where(entry => CatalogModGames.Contains(entry.Id)).ToArray();
        if (ModGame == null) {
            Pages.Controls.Add(Copy("Pick a game to manage its mods.",10,Muted));
            var picker = new Panel { Height = 264, Margin = new Padding(0,10,0,0) };
            foreach (var entry in games.OrderByDescending(CatalogReady)) {
                var game = entry;
                var cover = new WallpaperPanel(game.Cover) { Size = new Size(176,264), Cursor = Cursors.Hand };
                if (Tactical) using (var outline = Surface.Outline(cover.ClientRectangle,13,true)) cover.Region = new Region(outline);
                Action openGame = delegate { ModGame = game; ModTab = 0; ShowPage(); };
                AddGamePickerCaption(cover,game.Title,openGame);
                var installed = UsesClientServerBrowser(game) ? 0 : LocalModFolders(game).Count()+ManagedModRecords(game).Length;
                if (installed > 0) {
                    var badge = Copy(String.Format(InterfaceCulture,T("{0} installed"),installed),8,Base,true);
                    badge.BackColor = Accent;
                    badge.Location = new Point(10,10);
                    badge.Padding = new Padding(6,3,6,3);
                    badge.Click += delegate { openGame(); };
                    cover.Controls.Add(badge);
                }
                picker.Controls.Add(cover);
            }
            picker.Resize += delegate { LayoutModGrid(picker,176,264,20); };
            Pages.Controls.Add(picker);
            return;
        }

        var selected = ModGame;
        Pages.Controls.Add(HubHero(selected,games,delegate { ModGame = null; ModTab = 0; ShowPage(); },
            entry => { ModGame = entry; ModTab = 0; ShowPage(); }));
        if(ShowAdditionalModResources(selected))return;
        if(UsesClientServerBrowser(selected)) {
            string client=selected.Id=="bf3"?"Venice Unleashed":selected.Id=="bf4"?"Warsaw Revamped":selected.Id=="swbf2"?"KYBER":selected.Id=="bfv"?"TONGA / DISPATCH":"MARNE / DISPATCH";
            string description=selected.Id=="swbf2"?"Manage mod collections in KYBER and download required mods when joining supported servers.":selected.Id=="bf3"?"Join modded VU servers to download their required mods automatically. Server owners can use the official mod setup guide."
                :selected.Id=="bf4"?"Open Warsaw Revamped to find community servers running custom mods."
                :"Open DISPATCH, select the game, then use Mods to browse and manage supported mods.";
            var info=Box("Mods in "+client,description);
            info.Tag="Client mods";
            var open=Action(CatalogReady(selected)?"Open "+client:"Setup "+selected.Title,delegate {
                if(CatalogReady(selected)) StartCatalogMode(selected,0);else ShowCatalogSetup(selected);
            },true);
            open.Enabled=!Offline;info.Controls.Add(open);
            string resource=selected.Id=="swbf2"?"https://kyber.gg/":selected.Id=="bf3"?"https://docs.veniceunleashed.net/hosting/mods/":selected.Id=="bf4"?"https://warsaw.gg/":"https://mods.marne.io";
            var browse=Action(selected.Id=="swbf2"?"KYBER help and resources":selected.Id=="bf3"?"Mod setup guide":selected.Id=="bf4"?"Warsaw Revamped website":"Browse MARNE mods",delegate {OpenTarget(resource);});
            browse.Enabled=!Offline;info.Controls.Add(browse);
            return;
        }
        var tabs = Row();
        tabs.Margin = new Padding(0,0,0,14);
        string[] titles = {"Workshop",T("Installed") + "  " + (LocalModFolders(selected).Count()+ManagedModRecords(selected).Length),"Import"};
        for (int i=0;i<titles.Length;i++) {
            int index = i;
            var tab=HubChip(titles[i],delegate { ModTab = index; ShowPage(); },i == 2 ? 91 : 110,ModTab == i);tab.Enabled=i!=2 || CanImportMods(selected);tabs.Controls.Add(tab);
        }
        Pages.Controls.Add(tabs);
        if (ModTab == 1) {
            ShowManagedMods(selected);
            var grid = new Panel { Height = 0, Margin = Padding.Empty };
            var folders = LocalModFolders(selected).ToArray();
            foreach (string folder in folders) {
                var card = new SettingsTile(Tactical,Dark,NavyDark,true) { Size = new Size(236,108), BackColor = Card };
                Surface.Decorate(card,Tactical ? 4 : 12,BorderColor);
                var title = Copy(Path.GetFileName(folder),11,Ink,true);
                title.AutoSize = false;
                title.SetBounds(12,11,210,30);
                title.AutoEllipsis = true;
                var open = HubChip("Browse local files",delegate { OpenTarget(folder); },199);
                open.Location = new Point(12,52);
                card.Controls.AddRange(new Control[] {title,open});
                grid.Controls.Add(card);
            }
            grid.Resize += delegate { LayoutModGrid(grid,236,108,16); };
            if (folders.Length == 0 && ManagedModRecords(selected).Length==0) Pages.Controls.Add(Copy("No local mods found.",10,Muted));
            else Pages.Controls.Add(grid);
        } else if (ModTab == 2) {
            var info = Box("Import a local mod","Open the game’s mod folder to place files provided by the mod author.");
            info.Controls.Add(Action("Import folder",delegate{ImportModFolder(selected);},true));
            info.Controls.Add(Action("Import ZIP",delegate{ImportModZip(selected);}));
            var action = Action("Open mod folder",delegate {
                if (!CatalogReady(selected)) { ShowCatalogSetup(selected); return; }
                var folder = ModsFolder(selected);
                try { Directory.CreateDirectory(folder); OpenTarget(folder); }
                catch (Exception ex) { Error("Could not open the mod folder.",ex); }
            },true);
            info.Controls.Add(action);
        } else {
            ShowWorkshopGrid(selected);
        }
    }

    IEnumerable<string> LocalModFolders(CatalogGame game) {
        if (!CatalogReady(game)) return new string[0];
        string mods = ModsFolder(game);
        try {
            var roots=ModRoots(game);var owned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var record in ManagedModRecords(game))foreach(var file in record.files){var pieces=file.path.Split('/');if(pieces.Length>1 && (pieces[0]=="mods" || pieces[0]=="usermaps") && roots.ContainsKey(file.root))owned.Add(Path.GetFullPath(Path.Combine(roots[file.root],pieces[0],pieces[1])));}
            return new[] { mods,Path.Combine(Path.GetDirectoryName(mods),"usermaps") }
                .Where(Directory.Exists).SelectMany(path => Directory.GetDirectories(path)).Where(path=>!owned.Contains(Path.GetFullPath(path))).ToArray();
        } catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }

    static void LayoutModGrid(Panel grid,int width,int height,int gap) {
        int columns = Math.Max(1,(grid.Width+gap)/(width+gap));
        for (int i=0;i<grid.Controls.Count;i++) grid.Controls[i].Location = new Point((i%columns)*(width+gap),(i/columns)*(height+gap));
        grid.Height = grid.Controls.Count == 0 ? 0 : grid.Controls[grid.Controls.Count-1].Bottom;
    }

    void ShowWorkshopGrid(CatalogGame game) {
        var toolbar = new Panel { Height = 49, Margin = Padding.Empty };
        var left = new FlowLayoutPanel { Height = 42, WrapContents = false };
        var query = new TextBox { ForeColor = Ink, MaxLength = 90, AccessibleName = T("Search the Workshop") };
        SetFriendsHint(query,"Search the Workshop");
        left.Controls.Add(FrameInput(query,255));
        string kind = "all";
        int current = 1, total = 0;
        bool busy = false;
        Action load = delegate {};
        var chips = new List<Button>();
        foreach (string item in new[] {"all","map","mod"}) {
            string filter = item;
            var chip = HubChip(item == "all" ? "All" : item == "map" ? "Maps" : "Mods",delegate {
                if (busy) return;
                kind = filter;
                current = 1;
                foreach (var candidate in chips) SelectHubChip(candidate,Equals(candidate.Tag,kind));
                load();
            },61,item == "all");
            chip.Tag = item;
            left.Controls.Add(chip);
            chips.Add(chip);
        }
        var sort = HubDropdown(new[] {T("Most subscribed"),T("Recently updated"),T("Name")},0,180);
        toolbar.Controls.AddRange(new Control[] {left,sort});
        toolbar.Resize += delegate {
            sort.Location = new Point(Math.Max(0,toolbar.Width-sort.Width),4);
            left.Width = Math.Max(280,sort.Left-8);
            if (toolbar.Width < 640) {
                toolbar.Height = 80;
                sort.Top = 45;
                left.Width = toolbar.Width;
            } else toolbar.Height = 49;
        };
        Pages.Controls.Add(toolbar);
        var status = Copy("",9,Muted);
        Pages.Controls.Add(status);
        var grid = new Panel { Height = 0, Margin = Padding.Empty };
        grid.Resize += delegate { LayoutModGrid(grid,236,273,15); };
        Pages.Controls.Add(grid);
        var previous = HubChip("Previous",delegate { if (!busy && current > 1) { current--; load(); } },91);
        var next = HubChip("Next",delegate { if (!busy && current*60 < total) { current++; load(); } },78);
        previous.Enabled = next.Enabled = false;
        var pages = Row(previous,next);
        Pages.Controls.Add(pages);
        load = async delegate {
            if (busy || grid.IsDisposed) return;
            if (Offline) { status.Text = T("Unavailable in offline mode."); return; }
            busy = true;
            previous.Enabled = next.Enabled = false;
            status.Text = T("Loading mods…");
            try {
                string sortKey = sort.SelectedIndex == 1 ? "recent" : sort.SelectedIndex == 2 ? "name" : "popular";
                string url = "/v1/search?archives=1&game=" + game.Id + "&kind=" + kind +
                    "&sort=" + sortKey + "&page=" + current + "&query=" + Uri.EscapeDataString(query.Text.Trim());
                string json = await FetchModCatalog(url);
                if (grid.IsDisposed) return;
                var payload = (Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(json);
                total = Math.Max(0,ServerNumber(payload,"total"));
                grid.SuspendLayout();
                try {
                    foreach (Control old in grid.Controls.Cast<Control>().ToArray()) old.Dispose();
                    foreach (var item in ((object[])payload["items"]).OfType<Dictionary<string,object>>())
                        grid.Controls.Add(CreateWorkshopCard(game,item));
                    LayoutModGrid(grid,236,273,15);
                } finally { grid.ResumeLayout(false); }
                status.Text = total == 0 ? T("No mods found.") : "";
                Fit();
            } catch (Exception) {
                if (!grid.IsDisposed) status.Text = T("Could not load the mod catalog.");
            } finally {
                busy = false;
                if (!grid.IsDisposed) { previous.Enabled = current > 1; next.Enabled = current*60 < total; }
            }
        };
        sort.SelectedIndexChanged += delegate { current = 1; load(); };
        query.KeyDown += delegate(object sender,KeyEventArgs e) {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            current = 1;
            load();
        };
        if (IsHandleCreated) BeginInvoke(load);
        else grid.HandleCreated += delegate { BeginInvoke(load); };
    }

    Control CreateWorkshopCard(CatalogGame game,Dictionary<string,object> item) {
        var card = new SettingsTile(Tactical,Dark,NavyDark,true) { Size = new Size(236,273), BackColor = Card };
        Surface.Decorate(card,Tactical ? 11 : 9,BorderColor,Tactical);
        var image = new PictureBox { Location = Point.Empty, Size = new Size(236,131), BackColor = TileColor, SizeMode = PictureBoxSizeMode.Zoom };
        var badge = Copy(ModFlag(item,"comingSoon")?"COMING SOON":ServerText(item,"kind").ToUpperInvariant(),8,Ink,true);
        badge.Location = new Point(10,10);
        badge.Padding = new Padding(5,2,5,2);
        badge.BackColor = Surface.Blend(Card,Accent,.35f);
        image.Controls.Add(badge);
        string name = Regex.Replace(ServerText(item,"title"),@"\^[0-9]","");
        string id = ServerText(item,"id");
        var title = Copy(name,10,Ink,true);
        title.SetBounds(13,141,209,26);
        title.AutoSize = false;
        title.AutoEllipsis = true;
        var author = Copy("by " + ServerText(item,"author"),9,Muted);
        author.SetBounds(13,170,209,20);
        author.AutoSize = false;
        author.AutoEllipsis = true;
        object size;
        string bytes = item.TryGetValue("size",out size) && (size is int || size is long) && Convert.ToDouble(size)>0
            ? TransferSize(Convert.ToDouble(size)) : "";
        var small = Copy(String.Format(InterfaceCulture,"{0:N0} {1}    {2}",Math.Max(0,ServerNumber(item,"subscribers")),
            T("subscribers"),bytes),8,Muted);
        if(game.Id!="bo3")small.Text=(ServerText(item,"version").Length>0?"v"+ServerText(item,"version")+"   ":"")+bytes+(ModFlag(item,"changesGameFiles")?" · changes game files":"");
        small.Location = new Point(13,194);
        bool steam = game.Id == "bo3" && id.Length > 0 && id.All(Char.IsDigit);
        var button = HubChip("View / install",delegate { OpenWorkshopCard(game,id,name,steam); },209,true);
        button.SetBounds(13,218,209,39);
        card.Controls.AddRange(new Control[] {image,title,author,small,button});
        image.Disposed += delegate { if (image.Image != null) image.Image.Dispose(); };
        LoadWorkshopThumbnail(image,ServerText(item,"preview"));
        return card;
    }

    async void LoadWorkshopThumbnail(PictureBox picture,string url) {
        Uri uri;
        if (!Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme != "https" || !uri.IsDefaultPort ||
            !new[] {"images.steamusercontent.com","steamuserimages-a.akamaihd.net","workshop.cbservers.dev","workshop.cbservers.xyz"}
                .Contains(uri.Host,StringComparer.OrdinalIgnoreCase)) return;
        await ModImageSlots.WaitAsync();
        try {
            if (picture.IsDisposed) return;
            using (var response = await PlayerCountsClient.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead)) {
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 2097152) return;
                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var data = new MemoryStream()) {
                    var buffer = new byte[16384];
                    int count;
                    while ((count = await stream.ReadAsync(buffer,0,buffer.Length)) > 0) {
                        if (picture.IsDisposed || data.Length + count > 2097152) return;
                        data.Write(buffer,0,count);
                    }
                    data.Position = 0;
                    using (var source = Image.FromStream(data,true,true))
                        if (!picture.IsDisposed && source.Width <= 4096 && source.Height <= 4096) picture.Image = new Bitmap(source);
                }
            }
        } catch (Exception) {} finally { ModImageSlots.Release(); }
    }

    async void OpenWorkshopCard(CatalogGame game,string id,string title,bool steam) {
        if (Offline || !Regex.IsMatch(id ?? "",@"^[A-Za-z0-9_.-]{1,100}$")) return;
        try {
            string json = await FetchModCatalog("/v1/item?archives=1&game=" + game.Id + "&id=" + Uri.EscapeDataString(id));
            if (IsDisposed) return;
            var data = (Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(json);
            object item;
            var entry = data.TryGetValue("item",out item) ? item as Dictionary<string,object> : data;
            if(entry==null)throw new IOException("Mod details are missing.");
            ShowModDetails(game,id,entry);
        } catch (Exception ex) { if (!IsDisposed) Error("Could not open the mod details.",ex); }
    }
}
