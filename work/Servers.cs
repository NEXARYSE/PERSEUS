using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    sealed class ListedServer {
        public string Address, Name, Map, Mode, GameType, Region, Badge, Note, Discord, GameTypeLabel;
        public int Players, Capacity, Ping, Bots;
        public bool PlayersUnknown;
        public int FeaturedRank = -1;
    }

    CatalogGame ServerGame;
    static bool UsesClientServerBrowser(CatalogGame game) {
        return game.CommunityNative || game.Id=="tf2" || game.Id=="mw2019" || game.Id=="swbf2" || game.Id=="bf3" || game.Id=="bf4" || game.Id=="bf1" || game.Id=="bfv" || game.BattleCat;
    }
    static bool HasServerList(CatalogGame game) { return true; }
    static bool HasPublicServerFeed(CatalogGame game) { return UsesClientServerBrowser(game) || game.Id!="bo4" && PublicGameIds.ContainsKey(game.Id); }

    static bool IsNexaverseServer(string name) {
        string plain = System.Text.RegularExpressions.Regex.Replace(name ?? "",@"\^[0-9]","");
        return System.Text.RegularExpressions.Regex.IsMatch(plain,@"^\s*nexaverse(?:\s*\||\s+[0-9]+\s*$|\s+Christmas\s+Event\s*$)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }

    static bool HiddenNexaverseServer(string name,string address) {
        string plain = System.Text.RegularExpressions.Regex.Replace(name ?? "",@"\^[0-9]","");
        return plain.IndexOf("nexaverse",StringComparison.OrdinalIgnoreCase) >= 0 ||
            (address ?? "").StartsWith(WorldWarIIHost + ":",StringComparison.Ordinal);
    }

    static async Task<List<ListedServer>> FetchWorldWarIICommunityServers() {
        Exception failure = null;
        foreach (var domain in new[] {"cbservers.dev","cbservers.xyz"}) {
            try { return ReadServerList(await PlayerCountsClient.GetStringAsync("https://servers." + domain + "/v1/servers?game=s2x")); }
            catch (System.Net.Http.HttpRequestException ex) { failure = ex; }
            catch (TaskCanceledException ex) { failure = ex; }
        }
        throw new System.Net.Http.HttpRequestException("Could not fetch the WWII community server list.",failure);
    }

    void ShowServers() {
        var heading = PageHeading("Servers");
        heading.Tag = "SettingsHeading";
        heading.AutoSize = false;
        heading.Height = 36;
        heading.Paint += delegate(object sender,PaintEventArgs e) {
            int x = TextRenderer.MeasureText(heading.Text,heading.Font).Width + 15;
            using (var pen = new Pen(BorderColor)) e.Graphics.DrawLine(pen,x,18,heading.Width,18);
        };
        Pages.Controls.Add(heading);
        Pages.Controls.Add(Copy("Find a server and jump in.",10,Muted));
        if (ServerGame == null) {
            Pages.Controls.Add(Copy("Pick a game to browse its servers.",10,Muted));
            var grid = new Panel { Height = 264, Margin = new Padding(0,10,0,0), Tag = "Servers overview" };
            foreach (var game in LauncherCatalog.Where(HasServerList).OrderByDescending(CatalogReady)) {
                var entry = game;
                var cover = new WallpaperPanel(entry.Cover) { Size = new Size(176,264), Tag = entry.Id, Cursor = Cursors.Hand };
                if (Tactical) using (var shape = Surface.Outline(cover.ClientRectangle,13,true)) cover.Region = new Region(shape);
                AddGamePickerCaption(cover,entry.Title,delegate { ServerGame = entry; ShowPage(); });

                var count = Copy("",8,Color.FromArgb(22,18,13),true);
                count.BackColor = Accent;
                count.Padding = new Padding(7,3,7,3);
                count.Location = new Point(11,11);
                count.Tag = "Server total";
                count.Click += delegate { ServerGame = entry; ShowPage(); };
                cover.Controls.Add(count);
                grid.Controls.Add(cover);
            }
            grid.Resize += delegate {
                int columns = Math.Max(1,(grid.Width+20)/196);
                for (int i=0;i<grid.Controls.Count;i++) grid.Controls[i].Location = new Point(i%columns*196,i/columns*284);
                grid.Height = grid.Controls[grid.Controls.Count-1].Bottom;
            };
            Pages.Controls.Add(grid);
            RefreshServerOverview();
            StartServerTotalPolling();
            return;
        }
        ShowServerList(ServerGame);
    }

    void AddGamePickerCaption(WallpaperPanel cover,string name,Action open) {
        var caption = (LauncherButton)Action(name,open);
        caption.ArtworkCaption = true;
        caption.AutoSize = false;
        caption.Font = BrandFont;
        caption.ForeColor = Color.White;
        caption.SetBounds(10,219,156,38);
        cover.Controls.Add(caption);
        cover.Click += delegate { caption.PerformClick(); };
    }

    void RefreshServerOverview() {
        var grid = Pages.Controls.OfType<Panel>().FirstOrDefault(control => Equals(control.Tag,"Servers overview"));
        if (grid == null) return;
        foreach (var card in grid.Controls.OfType<WallpaperPanel>()) {
            var badge=card.Controls.OfType<Label>().Single();
            long total;
            bool available=ServerTotals.TryGetValue((string)card.Tag,out total);
            var game=LauncherCatalog.Single(entry=>entry.Id==(string)card.Tag);
            badge.Text=available?String.Format(InterfaceCulture,PartialServerTotals.Contains((string)card.Tag)?"{0:N0}+ servers":"{0:N0} servers",total):HasPublicServerFeed(game)?"Servers unavailable":"No public server feed";
            badge.AccessibleName=badge.Text;
            badge.BackColor=available?Accent:Card;badge.ForeColor=available?Color.FromArgb(22,18,13):Muted;
            badge.Show();
        }
    }

    readonly Dictionary<string,long> ServerTotals=new Dictionary<string,long>();
    readonly HashSet<string> PartialServerTotals=new HashSet<string>();
    readonly System.Threading.SemaphoreSlim ServerTotalSlots=new System.Threading.SemaphoreSlim(4);
    DateTime LastServerTotalPoll;
    bool FetchingServerTotals;
    System.Windows.Forms.Timer ServerTotalsTimer;
    void StartServerTotalPolling() {
        if(Offline)return;
        if(ServerTotalsTimer==null) {
            ServerTotalsTimer=new System.Windows.Forms.Timer {Interval=1000};
            ServerTotalsTimer.Tick+=async delegate {
                if(RenderedPage!="Servers"){ServerTotalsTimer.Stop();return;}
                if(!Visible || WindowState==FormWindowState.Minimized)return;
                await RefreshServerTotals();
            };
            Disposed+=delegate {ServerTotalsTimer.Dispose();};
        }
        ServerTotalsTimer.Start();
    }
    static long ReadServiceServerTotal(string json,bool warsaw) {
        var parser=new JavaScriptSerializer {MaxJsonLength=1048576};
        object value=parser.DeserializeObject(json);
        if(value is string)value=parser.DeserializeObject((string)value);
        var root=value as Dictionary<string,object>;
        object data;
        if(root==null || !root.TryGetValue("data",out data))throw new FormatException("Server statistics missing.");
        var stats=data as Dictionary<string,object>;
        if(warsaw) {object nested;if(stats==null || !stats.TryGetValue("serverStatistics",out nested))throw new FormatException("Server statistics missing.");stats=nested as Dictionary<string,object>;}
        object count;
        if(stats==null || !stats.TryGetValue(warsaw?"onlineServerCount":"serversOnline",out count))throw new FormatException("Server total missing.");
        return VeniceNumber(count);
    }
    async Task RefreshServerTotals() {
        if(FetchingServerTotals || RenderedPage!="Servers" || Offline || DateTime.UtcNow-LastServerTotalPoll<TimeSpan.FromSeconds(60))return;
        LastServerTotalPoll=DateTime.UtcNow;FetchingServerTotals=true;
        try {
        await Task.WhenAll(LauncherCatalog.Where(HasPublicServerFeed).Select(async game=> {
            await ServerTotalSlots.WaitAsync();
            try {
                long count;
                if(game.Id=="halo2") count=(await FetchCartographerServers()).Count;
                else if(game.Id=="bfbc2") {count=(await FetchBflistServers(game.Id)).Count;PartialServerTotals.Add(game.Id);}
                else if(game.Id=="swbf2") count=await KyberServerCounts.Fetch();
                else if(game.Id=="bf3") {await RefreshVeniceCount();if(VeniceCount==null || !VeniceCountLive)throw new FormatException();count=VeniceCount.Servers;}
                else if(game.Id=="bf1" || game.Id=="bfv") count=ReadServiceServerTotal(await MarneCountClient.GetStringAsync(game.Id=="bf1"?MarneCountSource:MarneVCountSource),false);
                else if(game.Id=="bf4") {
                    using(var content=new System.Net.Http.StringContent(new JavaScriptSerializer().Serialize(new {query=WarsawCountQuery}),Encoding.UTF8,"application/json"))
                    using(var response=await WarsawCountClient.PostAsync(WarsawCountSource,content)) {response.EnsureSuccessStatusCode();count=ReadServiceServerTotal(await response.Content.ReadAsStringAsync(),true);}
                } else if(game.BattleCat) {
                    var values=await Task.WhenAll(FetchBattleCatOnline(BattleCatStatusUrl,OfficialStatusPin),FetchBattleCatOnline(MalsStatusUrl,MalsStatusPin));
                    count=values.LongCount(value=>value);if(count==0)throw new FormatException();
                    if(count<values.Length)PartialServerTotals.Add(game.Id);else PartialServerTotals.Remove(game.Id);
                } else if(game.Id=="tf2") count=(await FetchNorthstarServers()).Count;
                else if(game.Id=="mw2019") count=(await FetchModernWarfareServers()).Count;
                else {
                    var servers=game.WorldWarII?await FetchWorldWarIICommunityServers():ReadServerList(await PlayerCountsClient.GetStringAsync("https://servers.cbservers.dev/v1/servers?game="+PublicGameIds[game.Id]));
                    count=servers.Select(server=>server.Address).Distinct(StringComparer.OrdinalIgnoreCase).LongCount();
                }
                ServerTotals[game.Id]=count;
            } catch(System.Net.Http.HttpRequestException) {ServerTotals.Remove(game.Id);}
            catch(TaskCanceledException) {ServerTotals.Remove(game.Id);}
            catch(FormatException) {ServerTotals.Remove(game.Id);}
            catch(InvalidOperationException) {ServerTotals.Remove(game.Id);}
            catch(ArgumentException) {ServerTotals.Remove(game.Id);}
            catch(System.IO.IOException) {ServerTotals.Remove(game.Id);}
            catch(KeyNotFoundException) {ServerTotals.Remove(game.Id);}
            catch(InvalidCastException) {ServerTotals.Remove(game.Id);}
            finally {ServerTotalSlots.Release();if(!IsDisposed && RenderedPage=="Servers")RefreshServerOverview();}
        }));
        } finally {FetchingServerTotals=false;}
    }
    Font HubTitleFont { get { return TacticalType ? TacticalFonts.Get(23,true) : Font; } }

    Panel HubHero(CatalogGame game,CatalogGame[] games,Action back,Action<CatalogGame> select) {
        var hero = new WallpaperPanel(game.Hero) { Height = 132, Margin = new Padding(0,13,0,17),
            Showcase = true, HubBackdrop = true };
        Surface.Decorate(hero,3,BorderColor);
        var returnButton = HubChip("Back",back,58);
        var pick = HubDropdown(games.Select(entry => entry.Title).ToArray(),Array.IndexOf(games,game),266);
        pick.Font = HubTitleFont;
        pick.FlatStyle = FlatStyle.Flat;
        pick.SelectedIndexChanged += delegate { select(games[pick.SelectedIndex]); };
        bool ready = CatalogReady(game);
        var action = HubChip(game.ComingSoon ? "COMING SOON" : ready ? "Play" : "Setup",delegate {
            if (CatalogReady(game)) CatalogActivate(game);
            else ShowCatalogSetup(game);
        },72,true);
        if(game.ComingSoon)action.Enabled=false;
        var gamePage = HubChip("Game page",delegate { OpenGamePage(game); },104);
        hero.Controls.AddRange(new Control[] {returnButton,pick,action,gamePage});
        hero.Resize += delegate {
            int controlsLeft = returnButton.Width + 45;
            int actionsWidth = gamePage.Width + action.Width + 10;
            bool stacked = hero.Width < controlsLeft + 120 + actionsWidth + 46;
            hero.Height = stacked ? 148 : 132;
            returnButton.Location = new Point(23,stacked ? 29 : 49);
            action.Location = new Point(hero.Width-action.Width-23,stacked ? 81 : 49);
            gamePage.Location = new Point(action.Left-gamePage.Width-10,action.Top);
            pick.Location = new Point(controlsLeft,returnButton.Top);
            int pickRight = stacked ? hero.Width-23 : gamePage.Left-15;
            pick.Width = Math.Max(1,Math.Min(270,pickRight-pick.Left));
        };
        return hero;
    }

    Button HubChip(string label,Action click,int width,bool selected = false) {
        var button = Action(label,click,selected);
        button.AutoSize = false;
        button.MinimumSize = Size.Empty;
        button.Margin = new Padding(0,0,8,0);
        if (TacticalType) button.Font = TacticalFonts.Get(12,true);
        var chip = (LauncherButton)button;
        chip.UppercaseLabel = true;
        chip.LabelInset = 8;
        int labelWidth = TextRenderer.MeasureText(button.Text.ToUpperInvariant(),button.Font).Width;
        button.Size = new Size(Math.Max(width,labelWidth+36),34);
        return button;
    }

    void SelectHubChip(Button button,bool selected) {
        ((LauncherButton)button).Primary = selected;
        button.BackColor = selected ? Accent : Card;
        button.ForeColor = selected ? (Tactical ? Base : Color.White) : Muted;
        button.Invalidate();
    }

    ComboBox HubDropdown(string[] options,int index,int width) {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Card, ForeColor = Ink,
            Width = width, Margin = new Padding(0,5,8,0), FlatStyle = FlatStyle.Flat };
        combo.Items.AddRange(options);
        combo.SelectedIndex = index;
        return combo;
    }

    void ShowServerList(CatalogGame game,List<ListedServer> sample = null,Action<string> copyCommand = null) {
        var games = LauncherCatalog.Where(HasServerList).ToArray();
        Pages.Controls.Add(HubHero(game,games,delegate { ServerGame = null; ShowPage(); },
            entry => { ServerGame = entry; ShowPage(); }));
        if(sample==null && !HasPublicServerFeed(game)) {
            var info=Box(game.ComingSoon?"Coming soon":"No public server feed",game.ComingSoon?"Modern Warfare III (2023) support is coming soon. No public server list is connected yet.":game.Id=="cw"?"The regular T9 setup does not publish an online server list for PERSEUS. Local/private matches remain available through the game.":game.Id=="bo4"?"Project BO4 does not expose a supported public server feed for PERSEUS. Its native multiplayer options remain available after setup.":"This title currently has no supported public multiplayer server feed. A game installation is not required to browse feeds when one becomes available.");
            info.Tag="Unsupported server feed";Pages.Controls.Add(info);return;
        }
        if(game.Id=="mw2019") Pages.Controls.Add(Copy("Live CoD Reloaded servers. Open the client and select a server there to join.",9,Muted));
        if(game.Id=="tf2") Pages.Controls.Add(Copy("Live Northstar servers. Open Northstar, sign in normally and select the server in its browser to join.",9,Muted));
        if(game.Id=="halo2") Pages.Controls.Add(Copy("Public Cartographer sessions. Open Halo 2 and select the server after signing in normally.",9,Muted));
        if(game.Id=="bfbc2" || game.Id=="bf3") Pages.Controls.Add(Copy("Public bflist listings have limited coverage; some servers may be missing. Open the native client to join.",9,Muted));
        var container = new Panel { Height = 620, Margin = Padding.Empty, Tag = "Server results" };
        var toolbar = new Panel { Dock = DockStyle.Top, Height = 49 };
        var filters = new FlowLayoutPanel { Height = 41, WrapContents = false, BackColor = Base };
        var controls = new FlowLayoutPanel { Height = 41, Width = 409, WrapContents = false, BackColor = Base };
        var search = new TextBox { ForeColor = Ink, AccessibleName = T("Search servers or maps") };
        SetFriendsHint(search,"Search servers or maps");
        filters.Controls.Add(FrameInput(search,240));
        string mode = "";
        bool onlyFavorites = false, hideEmpty = false, hideFull = false, collapsed = false;
        Action filter = delegate {};
        var modes = new List<Button>();
        foreach (string entry in game.Executables.Length >= 3 ? new[] {"","MP","ZM"} : new[] {""}) {
            string selectedMode = entry;
            string label = entry == "MP" ? "Multiplayer" : entry == "ZM" ? "Zombies" : "All";
            var chip = HubChip(label,delegate {
                mode = selectedMode;
                foreach (var item in modes) SelectHubChip(item,Equals(item.Tag,mode));
                filter();
            },entry == "MP" ? 112 : entry == "ZM" ? 80 : 54,entry.Length == 0);
            chip.Tag = entry;
            modes.Add(chip);
            filters.Controls.Add(chip);
        }
        Func<string,int,Func<bool>,Action,Button> toggle = (label,width,current,toggleState) => {
            var chip = HubChip(label,delegate {},width);
            chip.Click += delegate { toggleState(); SelectHubChip(chip,current()); filter(); };
            return chip;
        };
        filters.Controls.AddRange(new Control[] {
            toggle("Favorites",94,()=>onlyFavorites,delegate { onlyFavorites=!onlyFavorites; }),
            toggle("Hide empty",103,()=>hideEmpty,delegate { hideEmpty=!hideEmpty; }),
            toggle("Hide full",96,()=>hideFull,delegate { hideFull=!hideFull; })
        });
        var regions = HubDropdown(new[] {T("All regions")},0,153);
        var order = HubDropdown(new[] {T("Most players"),T("Name"),T("Lowest ping")},0,153);
        var refresh = HubChip("Refresh",delegate {},86);
        controls.Controls.AddRange(new Control[] {regions,order,refresh});
        toolbar.Controls.AddRange(new Control[] {filters,controls});
        Action align = delegate {
            int filterWidth = filters.Controls.Cast<Control>().Sum(control => control.Width+control.Margin.Horizontal);
            controls.Width = controls.Controls.Cast<Control>().Sum(control => control.Width+control.Margin.Horizontal);
            bool single = toolbar.Width >= filterWidth+controls.Width;
            bool wrapFilters = toolbar.Width < filterWidth;
            bool wrapControls = toolbar.Width < controls.Width;
            if (wrapControls) controls.Width = toolbar.Width;
            filters.WrapContents = wrapFilters;
            controls.WrapContents = wrapControls;
            filters.Size = new Size(single ? toolbar.Width-controls.Width : toolbar.Width,wrapFilters ? 79 : 41);
            controls.Height = wrapControls ? 79 : 41;
            controls.Location = new Point(Math.Max(0,toolbar.Width-controls.Width),single ? 0 : filters.Height);
            toolbar.Height = single ? 49 : filters.Height+controls.Height;
        };
        toolbar.Resize += delegate { align(); };
        var status = Copy("",9,Muted);
        status.AutoSize = false;
        status.Dock = DockStyle.Fill;
        var freshness = Copy("",8,Muted);
        freshness.Dock = DockStyle.Right;
        freshness.Width = 206;
        freshness.AutoSize = false;
        freshness.TextAlign = ContentAlignment.MiddleRight;
        var statusRow = new Panel { Dock = DockStyle.Top, Height = 23, BackColor = Base };
        statusRow.Controls.AddRange(new Control[] {status,freshness});

        var table = new DataGridView {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, AllowUserToResizeColumns = false, RowHeadersVisible = false, MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, EnableHeadersVisualStyles = false,
            BackgroundColor = Base, BorderStyle = BorderStyle.None, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            ColumnHeadersHeight = 27, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            CellBorderStyle = DataGridViewCellBorderStyle.None, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
        };
        table.RowTemplate.Height = 54;
        table.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Base, ForeColor = Ink,
            SelectionBackColor = Base, SelectionForeColor = Ink, Font = NavFont };
        table.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Base, ForeColor = Muted, Font = NavFont };
        string copyLabel = T(UsesClientServerBrowser(game)?"Open":"Copy").ToUpperInvariant();
        var headings = new[] {"","Server","Map","Mode","Region","Players","Ping","",""};
        if(game.BattleCat)headings[2]="Status";
        int[] widths = {44,160,114,112,80,86,76,38,82};
        for (int i=0;i<headings.Length;i++) {
            string heading = T(headings[i]).ToUpperInvariant();
            int width = Math.Max(widths[i],TextRenderer.MeasureText(i == 8 ? copyLabel : heading,NavFont).Width+24);
            var column = new DataGridViewTextBoxColumn { HeaderText = heading,
                Width = width, MinimumWidth = width, SortMode = DataGridViewColumnSortMode.NotSortable };
            table.Columns.Add(column);
        }
        table.Resize += delegate {
            bool wide = table.Width >= 700;
            table.Columns[7].Visible = wide;
            var columns = table.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).ToArray();
            int extra = Math.Max(0,table.ClientSize.Width-columns.Sum(column => column.MinimumWidth)-20);
            table.Columns[1].Width = table.Columns[1].MinimumWidth+extra*55/100;
            table.Columns[2].Width = table.Columns[2].MinimumWidth+extra*27/100;
            table.Columns[3].Width = table.Columns[3].MinimumWidth+extra-extra*55/100-extra*27/100;
        };
        container.Controls.AddRange(new Control[] {table,statusRow,toolbar});
        Pages.Controls.Add(container);
        align();

        var servers = sample ?? new List<ListedServer>();
        string failure = null;
        bool loading = false;
        DateTime fetched = DateTime.MinValue;
        var favoriteIds = new HashSet<string>((Data.ServerFavorites ?? "").Split(new[] {'\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
        Func<ListedServer,string> favoriteKey = entry => game.Id + "|" + entry.Address;
        filter = delegate {
            string term = search.Text.Trim();
            string region = regions.SelectedIndex <= 0 ? null : regions.Text;
            var matching = servers.Where(entry =>
                (mode.Length == 0 || entry.Mode == mode) &&
                (!onlyFavorites || favoriteIds.Contains(favoriteKey(entry))) &&
                (!hideEmpty || entry.PlayersUnknown || entry.Players > 0) &&
                (!hideFull || entry.Capacity <= 0 || entry.Players < entry.Capacity) &&
                (region == null || entry.Region == region) &&
                (term.Length == 0 || entry.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Map.IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0));
            var displayed = (order.SelectedIndex == 1 ? matching.OrderBy(entry => entry.Name,StringComparer.CurrentCultureIgnoreCase)
                : order.SelectedIndex == 2 ? matching.OrderBy(entry => entry.Ping < 0 ? Int32.MaxValue : entry.Ping)
                : matching.OrderByDescending(entry => entry.Players)).ToArray();
            var featured = displayed.Where(entry => entry.FeaturedRank >= 0).OrderBy(entry => entry.FeaturedRank).ToArray();
            table.SuspendLayout();
            try {
                table.Rows.Clear();
                Action<ListedServer> add = entry => {
                    int index = table.Rows.Add(favoriteIds.Contains(favoriteKey(entry)) ? "★" : "☆",
                        entry.Name,entry.Map,entry.Mode + " · " + entry.GameType,entry.Region,
                        entry.PlayersUnknown ? "—" : entry.Capacity>0 ? entry.Players + "/" + entry.Capacity : entry.Players.ToString(),entry.Ping < 0 ? "—" : entry.Ping + "ms",
                        entry.Discord == null ? "" : "↗",copyLabel);
                    table.Rows[index].Tag = entry;
                    for (int column=1;column<=6;column++)
                        table.Rows[index].Cells[column].ToolTipText = Convert.ToString(table.Rows[index].Cells[column].Value,InterfaceCulture);
                    if(game.BattleCat && !String.IsNullOrEmpty(entry.Note))table.Rows[index].Cells[2].ToolTipText=entry.Note;
                    table.Rows[index].Cells[8].ToolTipText = UsesClientServerBrowser(game)?"Open the client to join this server":T("Copy connect command");
                    if (entry.Discord != null) table.Rows[index].Cells[7].ToolTipText = "Discord";
                };
                if (featured.Length > 0) {
                    int section = table.Rows.Add();
                    table.Rows[section].Tag = T("Featured").ToUpperInvariant() + "   " + featured.Length + (collapsed ? "  ▾" : "  ▴");
                    table.Rows[section].Height = 35;
                    if (!collapsed) foreach (var entry in featured) add(entry);
                }
                foreach (var entry in displayed) if (collapsed || entry.FeaturedRank < 0) add(entry);
                table.ClearSelection();
            } finally { table.ResumeLayout(); }
            status.Text = loading && servers.Count == 0 ? T("Loading servers…") : failure ?? String.Format(InterfaceCulture,
                T("{0} of {1} servers · {2} players"),displayed.Length,servers.Count,displayed.Sum(entry => (long)entry.Players).ToString("N0",InterfaceCulture)+(displayed.Any(entry=>entry.PlayersUnknown)?"+":""));
            freshness.Text = fetched == DateTime.MinValue ? "" : T("Updated") + " " + fetched.ToString("t",InterfaceCulture);
        };
        table.RowPrePaint += delegate(object sender,DataGridViewRowPrePaintEventArgs e) {
            var row = table.Rows[e.RowIndex];
            var entry = row.Tag as ListedServer;
            var group = row.Tag as string;
            if (entry == null && group == null) return;
            var bounds = Rectangle.Intersect(e.RowBounds,table.ClientRectangle);
            if (bounds.Width <= 4) return;
            var card = new Rectangle(bounds.Left,bounds.Top+3,bounds.Width-18,bounds.Height-6);
            bool highlighted = group != null || entry.FeaturedRank >= 0;
            Color fill = highlighted ? Surface.Blend(Card,Accent,.055f) : Card;
            using (var shell = Surface.Outline(card,3))
            using (var brush = new SolidBrush(fill))
            using (var border = new Pen(highlighted ? Surface.Blend(BorderColor,Accent,.54f) : BorderColor)) {
                e.Graphics.FillPath(brush,shell);
                e.Graphics.DrawPath(border,shell);
            }
            if (group != null) {
                TextRenderer.DrawText(e.Graphics,group,NavFont,Rectangle.Inflate(card,-7,0),Accent,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.Handled = true;
            } else e.PaintParts = DataGridViewPaintParts.ContentForeground;
        };
        table.CellPainting += delegate(object sender,DataGridViewCellPaintingEventArgs e) {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var entry = table.Rows[e.RowIndex].Tag as ListedServer;
            if (entry == null) return;
            string value = Convert.ToString(e.Value,InterfaceCulture);
            var bounds = Rectangle.Inflate(e.CellBounds,-5,0);
            Color color = e.ColumnIndex == 1 || e.ColumnIndex == 3 || e.ColumnIndex >= 7 ? Ink : Muted;
            if (e.ColumnIndex == 0 && favoriteIds.Contains(favoriteKey(entry))) color = Accent;
            if (e.ColumnIndex == 6 && entry.Ping >= 0) color = entry.Ping >= 180 ? Color.IndianRed : entry.Ping >= 100 ? Color.Gold : Accent;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (e.ColumnIndex == 0 || e.ColumnIndex >= 7) flags |= TextFormatFlags.HorizontalCenter;
            if (e.ColumnIndex >= 7 && value.Length > 0) {
                var button = Rectangle.Inflate(bounds,0,-10);
                using (var fill = new SolidBrush(NeutralButton)) e.Graphics.FillRectangle(fill,button);
                using (var border = new Pen(BorderColor)) e.Graphics.DrawRectangle(border,button);
            }
            if (e.ColumnIndex == 1 && !String.IsNullOrEmpty(entry.Badge)) {
                int badgeWidth = TextRenderer.MeasureText(entry.Badge,NavFont).Width+8;
                var badge = new Rectangle(bounds.Left,bounds.Top+17,badgeWidth,20);
                Color badgeFill = entry.Badge == "OFFICIAL" ? Accent : NeutralButton;
                using (var shape = Surface.Outline(badge,10))
                using (var fill = new SolidBrush(badgeFill)) e.Graphics.FillPath(fill,shape);
                TextRenderer.DrawText(e.Graphics,entry.Badge,NavFont,badge,entry.Badge == "OFFICIAL" ? Base : Ink,
                    flags | TextFormatFlags.HorizontalCenter);
                bounds.X += badgeWidth+7;
                bounds.Width -= badgeWidth+7;
                if (!String.IsNullOrEmpty(entry.Note)) {
                    TextRenderer.DrawText(e.Graphics,entry.Note,NavFont,new Rectangle(bounds.Left,bounds.Top+27,bounds.Width,17),Muted,flags);
                    bounds.Y += 7;
                    bounds.Height = 20;
                }
            }
            TextRenderer.DrawText(e.Graphics,value,NavFont,bounds,color,flags);
            e.Handled = true;
        };
        search.TextChanged += delegate { filter(); };
        regions.SelectedIndexChanged += delegate { filter(); };
        order.SelectedIndexChanged += delegate { filter(); };
        table.CellClick += delegate(object sender,DataGridViewCellEventArgs e) {
            if (e.RowIndex < 0) return;
            var entry = table.Rows[e.RowIndex].Tag as ListedServer;
            if (entry == null) { collapsed = !collapsed; filter(); return; }
            if (e.ColumnIndex == 0) {
                string key = favoriteKey(entry);
                if (!favoriteIds.Add(key)) favoriteIds.Remove(key);
                string previous = Data.ServerFavorites;
                Data.ServerFavorites = String.Join("\n",favoriteIds);
                if (!Save()) {
                    Data.ServerFavorites = previous;
                    if (!favoriteIds.Remove(key)) favoriteIds.Add(key);
                }
                filter();
            } else if (e.ColumnIndex == 7 && entry.Discord != null) OpenTarget(entry.Discord);
            else if (e.ColumnIndex == 8) {
                if(UsesClientServerBrowser(game)) {if(CatalogReady(game)) StartCatalogMode(game,0);else ShowCatalogSetup(game);return;}
                string command = "connect " + entry.Address;
                if (copyCommand == null) CopyServerCommand(command,status,filter);
                else copyCommand(command);
            }
        };

        Action load = async delegate {
            if (loading || container.IsDisposed) return;
            if (Offline) { failure = T("Unavailable in offline mode."); filter(); return; }
            failure = null;
            loading = true;
            refresh.Enabled = false;
            filter();
            try {
                if (UsesClientServerBrowser(game)) servers=await FetchClientServerList(game);
                else if (game.WorldWarII) servers = await FetchWorldWarIICommunityServers();
                else servers = ReadServerList(await PlayerCountsClient.GetStringAsync(
                    "https://servers.cbservers.dev/v1/servers?game=" + PublicGameIds[game.Id]));
                if (container.IsDisposed) return;
                fetched = DateTime.Now;
                string previousRegion = regions.Text;
                regions.Items.Clear();
                regions.Items.Add(T("All regions"));
                regions.Items.AddRange(servers.Select(entry => entry.Region).Where(value => value.Length > 0)
                    .Distinct().OrderBy(value => value).Cast<object>().ToArray());
                regions.SelectedIndex = Math.Max(0,regions.Items.IndexOf(previousRegion));
                filter();
                var probes = servers.Where(entry => !UsesClientServerBrowser(game) && entry.Ping < 0).OrderByDescending(entry => entry.FeaturedRank >= 0)
                    .ThenByDescending(entry => entry.Players).Take(24).ToArray();
                for (int start=0;start<probes.Length && !container.IsDisposed;start+=6)
                    await Task.WhenAll(probes.Skip(start).Take(6).Select(MeasureServerPing));
            } catch (Exception) {
                failure = game.Id=="bf3"?"The VU public server list is unavailable. Use Play or Setup above to browse in Venice Unleashed.":T("Could not refresh the server list.");
            } finally {
                loading = false;
                if (!container.IsDisposed) { refresh.Enabled = true; filter(); }
            }
        };
        refresh.Click += delegate { load(); };
        if (sample == null) {
            var refreshTimer = new System.Windows.Forms.Timer { Interval = 30000 + new Random().Next(5000) };
            refreshTimer.Tick += delegate { if (Visible && WindowState != FormWindowState.Minimized) load(); };
            container.Disposed += delegate { refreshTimer.Dispose(); };
            refreshTimer.Start();
            BeginInvoke(load);
        } else filter();
    }

    static async Task MeasureServerPing(ListedServer server) {
        var address = server.Address.Split(':');
        var ip = IPAddress.Parse(address[0]);
        byte[] bytes = ip.GetAddressBytes();
        if (bytes[0] == 0 || bytes[0] == 10 || bytes[0] == 127 || bytes[0] >= 224 ||
            (bytes[0] == 169 && bytes[1] == 254) || (bytes[0] == 192 && (bytes[1] == 168 || bytes[1] == 0)) ||
            (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
            (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) ||
            (bytes[0] == 198 && (bytes[1] == 18 || bytes[1] == 19))) return;
        byte[] request = new byte[] {255,255,255,255}.Concat(Encoding.ASCII.GetBytes("getinfo xxx\n")).ToArray();
        using (var socket = new UdpClient(AddressFamily.InterNetwork)) {
            try {
                socket.Connect(ip,Int32.Parse(address[1],CultureInfo.InvariantCulture));
                var clock = Stopwatch.StartNew();
                await socket.SendAsync(request,request.Length).ConfigureAwait(false);
                var response = socket.ReceiveAsync();
                if (await Task.WhenAny(response,Task.Delay(650)).ConfigureAwait(false) != response) return;
                if ((await response.ConfigureAwait(false)).Buffer.Length >= 5)
                    server.Ping = Math.Max(1,(int)clock.ElapsedMilliseconds);
            } catch (SocketException) {}
        }
    }

    static List<ListedServer> ReadServerList(string json) {
        var data = (Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(json);
        var entries = (object[])data["servers"];
        var result = new List<ListedServer>();
        foreach (var entry in entries.OfType<Dictionary<string,object>>()) {
            string address = ServerText(entry,"id");
            if (HiddenNexaverseServer(ServerText(entry,"name"),address)) continue;
            IPAddress ip;
            int port;
            string[] parts = address.Split(':');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0],out ip) || ip.AddressFamily != AddressFamily.InterNetwork ||
                ip.ToString() != parts[0] || !Int32.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out port) ||
                port < 1 || port > 65535) continue;
            object tags;
            var metadata = entry.TryGetValue("tag",out tags) ? tags as Dictionary<string,object> : null;
            var rank = metadata == null ? -1 : ServerNumber(metadata,"featured");
            string badge = metadata == null ? "" : ServerText(metadata,"label").ToUpperInvariant();
            if (badge != "OFFICIAL" && badge != "CONTRIBUTOR" && badge != "EVENT") badge = "";
            string note = metadata == null ? "" : ServerText(metadata,"note");
            if (note.Equals("CB Servers",StringComparison.OrdinalIgnoreCase)) note = "";
            Uri invite;
            string discord = metadata != null && Uri.TryCreate(ServerText(metadata,"discord"),UriKind.Absolute,out invite) &&
                invite.Scheme == "https" && (invite.Host == "discord.com" || invite.Host == "discord.gg") && invite.UserInfo.Length == 0
                ? invite.AbsoluteUri : null;
            result.Add(new ListedServer { Address = address, Name = ServerText(entry,"name"), Map = ServerText(entry,"map"),
                Mode = ServerText(entry,"mode").ToUpperInvariant(), GameType = ServerText(entry,"gametype").ToUpperInvariant(),
                Region = ServerText(entry,"region").ToUpperInvariant(), Players = Math.Max(0,ServerNumber(entry,"players")),
                Bots = Math.Max(0,ServerNumber(entry,"bots")),
                Capacity = Math.Max(0,ServerNumber(entry,"maxPlayers")), Ping = ServerNumber(entry,"ping"), FeaturedRank = rank, Badge = badge, Note = note, Discord = discord });
        }
        return result;
    }

    static string ServerText(Dictionary<string,object> entry,string key) {
        object value;
        return entry.TryGetValue(key,out value) ? value as string ?? "" : "";
    }
    static int ServerNumber(Dictionary<string,object> entry,string key) {
        object value;
        return entry.TryGetValue(key,out value) && value is int ? (int)value : -1;
    }

    async void CopyServerCommand(string command,Label status,Action refreshStatus) {
        try {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText,command),true,5,30);
            if (status.IsDisposed) return;
            string message = String.Format(InterfaceCulture,T("Copied: {0}"),command);
            status.Text = message;
            await Task.Delay(2500);
            if (!status.IsDisposed && status.Text == message) refreshStatus();
        } catch (System.Runtime.InteropServices.ExternalException ex) {
            Error(T("Could not copy the connect command."),ex);
        }
    }
}
