using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Web.Script.Serialization;

public class GamePlacement {
    public string Id, Folder;
    public int Mode = -1;
}

partial class Launcher {
    sealed class CatalogGame {
        public readonly string Id, Title;
        public readonly string[] Executables, Clients, ClientModes, RequiredComponents, ModeArguments;
        public readonly string DefaultArguments;
        Bitmap cover,hero,logo,sidebarIcon;
        public CatalogGame(string id,string title,string executables,string clients = "",string clientModes = "",
            string requiredComponents = "",string modeArguments = "",string defaultArguments = "") {
            Id = id;
            Title = title;
            Executables = executables.Split('|');
            Clients = clients.Length == 0 ? new string[0] : clients.Split('|');
            ClientModes = clientModes.Length == 0 ? new string[0] : clientModes.Split('|');
            RequiredComponents = requiredComponents.Length == 0 ? new string[0] : requiredComponents.Split('|');
            ModeArguments = modeArguments.Length == 0 ? new string[0] : modeArguments.Split('|');
            DefaultArguments = defaultArguments;
        }
        public bool ColdWar { get { return Id == "cw"; } }
        public bool Horizon { get { return Id == "hmw"; } }
        public bool WorldWarII { get { return Id == "ww2"; } }
        public bool BattleCat { get { return Id == "xdefiant"; } }
        public bool ComingSoon { get { return Id == "mw2023" && String.IsNullOrWhiteSpace(Executables[0]); } }
        public bool CommunityNative { get { return Id == "halo2" || Id == "bfbc2"; } }
        public bool DirectDownload { get { return !ComingSoon && !CommunityNative && !ColdWar && Id != "mw2023" && Id != "tf2" && Id != "mw2019" && Id != "vanguard" && Id != "bf3" && Id != "bf4" && Id != "bf1" && Id != "bfv" && Id != "swbf2" && !BattleCat; } }
        public Bitmap Cover {
            get {
                if (cover == null) cover = WallpaperPanel.LoadArtwork(ColdWar ? "ColdWarCover.png"
                    : Id == "bo2" ? "BlackOpsIICover.jpg" : Id + (Id == "halo2" || Id == "coduo" || Id == "mw2019" || Id == "vanguard" || Id == "bf3" || Id == "bf4" || Id == "bfv" || Id == "swbf2" || BattleCat ? ".png" : ".jpg"));
                return cover;
            }
        }
        public Bitmap Hero {
            get {
                if (ColdWar) return null;
                if (hero == null) hero = WallpaperPanel.LoadArtwork(Id + (Id == "halo2" || Id == "bf1" ? ".hero.png" : ".hero.jpg"));
                return hero;
            }
        }
        public Bitmap Logo { get { return logo ?? (logo = WallpaperPanel.LoadOptionalArtwork(Id + ".logo.png")); } }
        Bitmap featuredArtwork;
        public Bitmap FeaturedArtwork { get { return Id=="halo2" ? (featuredArtwork ?? (featuredArtwork=WallpaperPanel.LoadArtwork("halo2.featured.jpg"))) : Hero; } }
        public Bitmap FeaturedLogo { get { return Id=="halo2" ? null : Logo; } }
        public Bitmap SidebarIcon { get { return sidebarIcon ?? (sidebarIcon = WallpaperPanel.LoadOptionalArtwork(Id + ".icon.png")); } }
    }

    static readonly CatalogGame[] LauncherCatalog = {
        new CatalogGame("cod1","Call of Duty","CoDSP.exe|CoDMP.exe","cod1",defaultArguments:"+set com_hunkmegs 512 +set r_lodbias -1000"),
        new CatalogGame("coduo","United Offensive","CoDUOSP.exe|CoDUOMP.exe","coduo"),
        new CatalogGame("halo2","Halo 2","halo2.exe","Project Cartographer"),
        new CatalogGame("cod2","Call of Duty 2","CoD2SP_s.exe|CoD2MP_s.exe","cod2x"),
        new CatalogGame("cod4","Call of Duty 4: Modern Warfare","iw3sp.exe|iw3mp.exe","iw3x|iw3sp-mod","iw3sp_mod.exe|iw3mp.exe"),
        new CatalogGame("waw","World at War","CoDWaW.exe|CoDWaWmp.exe|CoDWaW.exe","alt-launchers","plutonium.exe|plutonium.exe|plutonium.exe"),
        new CatalogGame("mw2r","Modern Warfare 2 Campaign Remastered","MW2CR.exe","h2-mod","h2-mod.exe",
            defaultArguments:"-singleplayer +set cg_auto_update 0"),
        new CatalogGame("mw2","Modern Warfare 2","iw4sp.exe|iw4mp.exe","iw4x","alterware-launcher.exe|iw4x.exe"),
        new CatalogGame("bfbc2","Battlefield: Bad Company 2","BFBC2Game.exe","Project Rome"),
        new CatalogGame("bo1","Black Ops","BlackOps.exe|BlackOpsMP.exe|BlackOps.exe","alt-launchers","plutonium.exe|plutonium.exe|plutonium.exe"),
        new CatalogGame("bf3","Battlefield 3","bf3.exe"),
        new CatalogGame("mw3","Modern Warfare 3","iw5sp.exe|iw5mp.exe","alt-launchers","alterware-launcher.exe|plutonium.exe"),
        new CatalogGame("bo2","Black Ops II","t6sp.exe|t6mp.exe|t6zm.exe","t6","T6SP-Mod.exe|plutonium.exe|plutonium.exe"),
        new CatalogGame("bf4","Battlefield 4","bf4.exe"),
        new CatalogGame("ghosts","Ghosts","iw6sp64_ship.exe|iw6mp64_ship.exe","iw6x","iw6x.exe|iw6x.exe",
            "sp|base","-singleplayer|-multiplayer","-noupdate"),
        new CatalogGame("aw","Advanced Warfare","s1_sp64_ship.exe|s1_mp64_ship.exe|s1_mp64_ship.exe|s1_mp64_ship.exe",
            "s1x","s1x.exe|s1x.exe|s1x.exe|s1x.exe","sp|base|dlc|base",
            "-singleplayer|-multiplayer|-zombies|-survival","-noupdate"),
        new CatalogGame("bo3","Black Ops III","BlackOps3.exe|BlackOps3.exe|BlackOps3.exe","boiii","boiii.exe|boiii.exe|boiii.exe"),
        new CatalogGame("bf1","Battlefield 1","bf1.exe"),
        new CatalogGame("tf2","Titanfall 2","Titanfall2.exe","Northstar","NorthstarLauncher.exe"),
        new CatalogGame("iw","Infinite Warfare","iw7_ship.exe|iw7_ship.exe|iw7_ship.exe","iw7-mod",
            "iw7-mod.exe|iw7-mod.exe|iw7-mod.exe","sp|base|base",defaultArguments:"-noupdate"),
        new CatalogGame("mwr","Modern Warfare Remastered","h1_sp64_ship.exe|h1_mp64_ship.exe","h1-mod",
            "h1-mod.exe|h1-mod.exe","sp|base","-singleplayer|-multiplayer","-noupdate"),
        new CatalogGame("ww2","World War II","s2_sp64_ship.exe|s2_mp64_ship.exe|s2_mp64_ship.exe",
            "s2x","s2x.exe|s2x.exe|s2x.exe","sp|mp|mp","-singleplayer|-multiplayer|-zombies +zombiesMode 1","-noupdate"),
        new CatalogGame("swbf2","STAR WARS Battlefront II","starwarsbattlefrontii.exe"),
        new CatalogGame("bo4","Black Ops 4","BlackOps4.exe","project-bo4","Launch Project BO4.exe",defaultArguments:"-online"),
        new CatalogGame("bfv","Battlefield V","bfv.exe"),
        new CatalogGame("hmw","HorizonMW","hmw-mod.exe",requiredComponents:"hmw"),
        new CatalogGame("mw2019","Modern Warfare (2019)",ModernWarfareReloaded.GameExecutable),
        new CatalogGame("cw","Black Ops Cold War","BlackOpsColdWar.exe|BlackOpsColdWar.exe|BlackOpsColdWar.exe"),
        new CatalogGame("mw2023","Modern Warfare III (2023)",MwiiiClient.StartScript,"Lumen"),
        new CatalogGame("xdefiant","XDefiant","XDefiant.exe","battlecat","BattleCatLauncher.exe")
    };
    static readonly string[] CatalogModes = { "Singleplayer","Multiplayer","Zombies","Survival" };
    static readonly string[] CatalogModeDetails = { "Play the campaign","Play online with others","Play Zombies","Play Survival" };
    int FeaturedGame;
    CancellationTokenSource CatalogDownload;
    CancellationTokenSource CatalogTransfer;
    TaskCompletionSource<bool> CatalogResume;
    Action CatalogRetry;
    Panel CatalogDownloadBar;
    Button CatalogDownloadCancel, CatalogDownloadPause;
    Label CatalogDownloadStatus, CatalogDownloadPercent;
    DownloadMeter CatalogDownloadMeter;
    string CatalogDownloadId;

    GamePlacement GamePlacementFor(CatalogGame game) { return Data.GamePlacements.FirstOrDefault(entry => entry.Id == game.Id); }
    string CatalogFolder(CatalogGame game) {
        var placement = GamePlacementFor(game);
        if (placement != null && !String.IsNullOrWhiteSpace(placement.Folder)) return placement.Folder;
        if (game.Id == "bo2" && !String.IsNullOrWhiteSpace(Data.BlackOpsIIPath)) return Data.BlackOpsIIPath;
        return Path.Combine(Folder,"Games",game.Title.Replace(":",""));
    }

    void StoreGamePlacement(CatalogGame game,string folder,int? mode) {
        var placement = GamePlacementFor(game);
        bool created = placement == null;
        if (created) { placement = new GamePlacement { Id = game.Id }; Data.GamePlacements.Add(placement); }
        string previous = placement.Folder;
        int previousMode = placement.Mode;
        if (folder != null) placement.Folder = folder;
        if (mode.HasValue) placement.Mode = mode.Value;
        if (!Save()) {
            if (created) Data.GamePlacements.Remove(placement);
            else { placement.Folder = previous; placement.Mode = previousMode; }
        }
    }

    bool CatalogModeReady(CatalogGame game,int mode) {
        if(game.Id=="mw2023")return mode==0 && MwiiiClient.Ready(CatalogFolder(game));
        if(game.ComingSoon)return false;
        if (game.ColdWar) return LinkedGame;
        if (game.CommunityNative) return CommunityClientInstaller.Ready(game.Id,CatalogFolder(game));
        if (game.Id == "tf2") return NorthstarInstaller.Ready(CatalogFolder(game));
        if (game.BattleCat) return BattleCatInstaller.Ready(CatalogFolder(game));
        if (game.Id == "bf3") return VeniceUnleashedInstaller.Ready(CatalogFolder(game));
        if (game.Id == "mw2019") return ModernWarfareReloaded.Ready(CatalogFolder(game));
        if (game.Id == "swbf2") return KyberInstaller.Ready(CatalogFolder(game));
        if (game.Id == "bf4") return WarsawRevampedInstaller.Ready(CatalogFolder(game));
        if (game.Id == "bf1" || game.Id == "bfv") return MarneInstaller.Ready(CatalogFolder(game),game.Id);
        if (game.Id == "vanguard") return false;
        string folder = CatalogFolder(game);
        if (game.Horizon && !File.Exists(Path.Combine(folder,"h1_mp64_ship.exe"))) return false;
        // A missing client can be repaired on Play; it must not hide a saved
        // base-game installation or make users download WWII again.
        string component = game.RequiredComponents.Length > mode ? game.RequiredComponents[mode]
            : game.Id == "bo3" ? new[] {"sp","mp","zm"}[mode]
            : game.Id == "bo2" && mode == 0 ? "sp" : "base";
        if (File.Exists(Path.Combine(folder,".perseus-install.lock")) &&
            (!BlackOpsIIInstaller.IsInstalled(folder,"base") || !BlackOpsIIInstaller.IsInstalled(folder,component))) return false;
        return File.Exists(Path.Combine(folder,game.Executables[mode])) || (game.Horizon && File.Exists(Path.Combine(folder,"h1_mp64_ship.exe"))) ||
            ((game.Id == "bo4" || game.Id == "mw2r") && CodExecutableVariants(game).Any(name => File.Exists(Path.Combine(folder,name))));
    }

    bool CatalogReady(CatalogGame game) {
        return Enumerable.Range(0,game.Executables.Length).Any(mode => CatalogModeReady(game,mode));
    }

    string CatalogActionLabel(CatalogGame game,bool ready) {
        if(game.Id=="mw2023")return ready ? "Play" : "Setup";
        return ready ? "Play" : game.CommunityNative || game.ColdWar || game.Id == "tf2" || game.Id == "swbf2" || game.Id == "bf3" || game.Id == "bf4" || (game.Id == "bf1" || game.Id == "bfv") ? "Setup" : game.DirectDownload || game.WorldWarII || game.BattleCat || game.Id == "mw2019" ? "Install" : "COMING SOON";
    }

    void UpdateCatalogAction(Button button,CatalogGame game) {
        bool ready = CatalogReady(game);
        button.Text = T(CatalogActionLabel(game,ready));
        button.Enabled = game.Id=="mw2023" || game.CommunityNative || game.ColdWar || game.Id == "tf2" || game.Id == "mw2019" || game.Id == "swbf2" || game.Id == "bfv" || ready || game.DirectDownload || game.Horizon || game.WorldWarII || game.BattleCat || game.Id == "bf3" || game.Id == "bf4" || game.Id == "bf1";
        ((LauncherButton)button).Primary = button.Enabled;
        button.BackColor = button.Enabled ? Accent : Color.FromArgb(49,49,49);
        button.ForeColor = button.Enabled ? (Tactical ? Base : Color.White) : Color.Gainsboro;
        button.AccessibleName = game.Title + " · " + button.Text;
    }

    void CatalogActivate(CatalogGame game) {
        if(game.Id=="mw2023"){if(CatalogReady(game))StartMwiiiClient(game);else ShowMwiiiArchiveSetup(game);return;}
        if(game.ComingSoon)return;

        if (CatalogDownloadId == game.Id) return;
        if (!CatalogReady(game)) { ShowCatalogSetup(game); return; }
        if (game.ColdWar) { Play(); return; }
        if (game.WorldWarII) { StartCatalogMode(game,1); return; }
        if (game.Executables.Length == 1) { StartCatalogMode(game,0); return; }
        var placement = GamePlacementFor(game);
        if (placement != null && placement.Mode >= 0 && placement.Mode < game.Executables.Length &&
            CatalogModeReady(game,placement.Mode)) {
            StartCatalogMode(game,placement.Mode);
            return;
        }
        using (var dialog = CatalogDialog("Select game mode",478,178 + 76*game.Executables.Length)) {
            var options = new List<RadioButton>();
            for (int mode = 0; mode < game.Executables.Length; mode++) {
                var option = CatalogChoice(dialog,CatalogModes[mode],CatalogModeDetails[mode],69 + mode*76,CatalogModeReady(game,mode),options);
                options.Add(option);
            }
            var initial = options.Skip(1).FirstOrDefault(option => option.Enabled) ?? options.FirstOrDefault(option => option.Enabled);
            if (initial == null) return;
            initial.Checked = true;
            var remember = new CheckBox { Text = T("Remember this choice"), AutoSize = true,
                Location = new Point(26,dialog.ClientSize.Height - 91) };
            dialog.Controls.Add(remember);
            CatalogDialogButtons(dialog,"Play");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            int selected = options.FindIndex(option => option.Checked);
            if (selected < 0 || !CatalogModeReady(game,selected)) return;
            if (remember.Checked) StoreGamePlacement(game,null,selected);
            StartCatalogMode(game,selected);
        }
    }

    async void StartCatalogMode(CatalogGame game,int mode,bool clientVerified = false) {
        if(game.Id=="mw2023"){StartMwiiiClient(game);return;}
        if(game.ComingSoon)return;
        if (game.CommunityNative) {StartCommunityClient(game);return;}
        if (game.Id == "tf2") {StartNorthstar(game);return;}
        if (game.Id == "bf3") {StartVenice(game);return;}
        if (game.Id == "mw2019") {StartModernWarfareReloaded(game);return;}
        if (game.Id == "swbf2") {StartKyber(game);return;}
        if (game.Id == "bf4") {StartWarsaw(game);return;}
        if (game.Id == "bf1" || game.Id == "bfv") {StartMarne(game);return;}
        if (game.ColdWar) { Play(); return; }
        string folder = CatalogFolder(game);
        if (game.BattleCat) {
            try {
                var start = BattleCatStartInfo(folder);
                BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName);
                if (!ConfirmBattleCatAccess()) return;
                OpenTarget(start.FileName,start.Arguments);
            }
            catch (Exception ex) { Error("Could not open BattleCat.",ex); }
            return;
        }
        if (ManagedCod(game) && !clientVerified) {
            if (Offline) { Error("Connect to the internet to verify and update the client before playing.",null); return; }
            if (CatalogDownload != null) { Error("Wait for the current installation to finish before playing.",null); return; }
            try { EnsureCodStopped(game); } catch (Exception ex) { Error("Close the game before verifying its client.",ex); return; }
            StartCatalogDownload(game,folder,new string[0],true,mode);
            return;
        }
        string original = Path.Combine(folder,game.Executables[mode]);
        string selected = game.ClientModes.Length > mode ? game.ClientModes[mode] : game.Executables[mode];
        string client = Path.Combine(folder,selected);
        if (game.WorldWarII && PreparingWorldWarII) return;
        if (game.WorldWarII) PreparingWorldWarII = true;
        try {
            if (game.WorldWarII) {
                if (System.Diagnostics.Process.GetProcessesByName("s2x").Length != 0)
                    throw new IOException("Close WWII before preparing its exact runtime.");
                if (Offline) throw new IOException("Connect to the internet to verify and prepare the WWII runtime.");
                RetireWorldWarIILegacyRules(Path.Combine(folder,".perseus-clients","s2x"));
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"s2x");
                RetireWorldWarIILegacyRules(appData);
                RetireWorldWarIILegacyRules(Path.Combine(folder,"s2x"));
                await BlackOpsIIInstaller.VerifyCurrentClients(folder,"ww2",new[] {"s2x"},null,CancellationToken.None);
                var start = WorldWarIIRuntimeStartInfo(folder,mode);
                start.Arguments = CodPlayerArguments("ww2","s2x.exe",start.Arguments,Data.PlayerName);
                OpenTarget(start.FileName,start.Arguments);
                return;
            }
            if (!File.Exists(client)) {
                if (ManagedCod(game)) throw new FileNotFoundException("The client is missing. Run Repair client before playing.",client);
                OpenTarget(original); return;
            }
            if (game.Id == "bo4") using (var key = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Blizzard Entertainment\Battle.net")) {}
            if (game.Horizon) BlackOpsIIInstaller.ApplyHorizonClientSettings(folder);
            if (selected == "plutonium.exe") {
                StartPlutonium(game,mode,folder,client);
                return;
            }
            if (game.Id == "cod4" && BlackOpsIIInstaller.IsInstalled(folder,"client")) {
                string runtime = Path.Combine(folder,".perseus-clients",mode == 0 ? "iw3sp-mod" : "iw3x");
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CallofDuty4MW");
                BlackOpsIIInstaller.DeployClientRuntime(runtime,appData);
            }
            if (selected == "boiii.exe" || selected == "iw7-mod.exe" || selected == "h1-mod.exe" || selected == "h2-mod.exe") {
                string runtime = Path.Combine(folder,".perseus-clients",game.Clients[0]);
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    selected == "iw7-mod.exe" ? Path.Combine("auroramod","iw7-mod") : game.Clients[0]);
                BlackOpsIIInstaller.DeployClientRuntime(runtime,appData);
            }
            string args = selected == "alterware-launcher.exe" ? (game.Id == "mw2" ? "iw4x-sp" : "iw5-mod")
                : selected == "iw3sp_mod.exe" ? "+set iw3sp_auto_update 0"
                : selected == "boiii.exe" ? "-launch -noupdate"
                : game.Id == "coduo" ? "+set com_hunkmegs 512 +set r_lodbias -1000"
                : game.DefaultArguments;
            if (game.ModeArguments.Length > mode) args = (args + " " + game.ModeArguments[mode]).Trim();
            args = CodPlayerArguments(game.Id,selected,args,Data.PlayerName);
            OpenTarget(client,args);
        } catch (Exception ex) { Error("Could not open the game client.",ex); }
        finally { if (game.WorldWarII) PreparingWorldWarII = false; }
    }

    static bool ManagedCod(CatalogGame game) {
        return new[] {"cod1","coduo","cod2","cod4","waw","mw2r","mw2","bo1","mw3","bo2","ghosts","aw","bo3","iw","mwr","bo4","hmw"}.Contains(game.Id);
    }

    static string[] CodExecutableVariants(CatalogGame game) {
        return game.Executables.Concat(game.Id == "bo4" ? new[] {"BlackOps4_boot.exe","Black Ops 4 Launcher.exe"}
            : game.Id == "mw2r" ? new[] {"MW2 Campaign Remastered Launcher.exe"} : new string[0]).Distinct().ToArray();
    }

    static void EnsureCodStopped(CatalogGame game) {
        var names = CodExecutableVariants(game).Concat(game.ClientModes).Where(name => name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names) foreach (var process in System.Diagnostics.Process.GetProcessesByName(name))
            using (process) { if (!process.HasExited) throw new IOException(game.Title + " or its client is already running."); }
    }

    internal static string CodPlayerArguments(string game,string executable,string arguments,string playerName) {
        if (String.IsNullOrWhiteSpace(playerName) || executable == "plutonium.exe" || executable == "alterware-launcher.exe" || game == "mw2r") return arguments;
        string name = new string(playerName.Where(c => !Char.IsControl(c) && c != '"' && c != '\\' && c != ';').Take(64).ToArray()).Trim();
        if (name.Length == 0) return arguments;
        return (arguments + (game == "bo3" || game == "bo4" ? " -name " : " +set name ") + "\"" + name + "\"").Trim();
    }

    internal static string CodPrerequisites(string id) {
        string versions = id == "cod1" || id == "coduo" || id == "cod2" ? "2005"
            : id == "cod4" ? "2005, 2008" : id == "waw" ? "2005, 2008, 2015–2022"
            : id == "bo2" ? "2010, 2012, 2015–2022" : id == "bo3" ? "2012, 2013, 2015–2022"
            : id == "mw2r" || id == "bo4" ? "2015–2022" : "2010, 2015–2022";
        return "Required prerequisites: Microsoft Visual C++ " + versions + "; DirectX June 2010" +
            (id == "bo3" ? "; Media Feature Pack on Windows N." : ".") + " Install the x86/x64 runtimes required by the client.";
    }

    void StartPlutonium(CatalogGame game,int mode,string folder,string launcher) {
        string prefix = game.Id == "bo2" ? "t6" : game.Id == "bo1" ? "t5" : game.Id == "waw" ? "t4" : "iw5";
        string modeName = mode == 1 ? prefix + "mp" : game.Id == "bo2" ? "t6zm" : prefix + "sp";
        string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Plutonium","config.json");
        bool ready = false;
        if (File.Exists(config)) {
            var serializer = new JavaScriptSerializer();
            try {
                var saved = serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(config));
                string key = prefix + "Path";
                object current;
                if (!saved.TryGetValue(key,out current) || !String.Equals(current as string,folder,StringComparison.OrdinalIgnoreCase)) {
                    saved[key] = folder;
                    string temporary = config + ".perseus-" + Guid.NewGuid().ToString("N");
                    try {
                        File.WriteAllText(temporary,serializer.Serialize(saved));
                        File.Replace(temporary,config,null);
                    } finally {
                        if (File.Exists(temporary)) File.Delete(temporary);
                    }
                }
                object token;
                ready = saved.TryGetValue("token",out token) && !String.IsNullOrWhiteSpace(token as string);
            } catch (IOException) {} catch (UnauthorizedAccessException) {} catch (ArgumentException) {} catch (InvalidOperationException) {}
        }
        if (ready && Registry.GetValue(@"HKEY_CLASSES_ROOT\plutonium\shell\open\command","",null) != null) {
            OpenTarget("plutonium://play/" + modeName);
        } else OpenTarget(launcher);
    }

    Form CatalogDialog(string title,int width,int height,int headerHeight = 56) {
        var dialog = new Form { Text = T(title), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(width,height), MinimizeBox = false,
            MaximizeBox = false, ShowInTaskbar = false, BackColor = Card, ForeColor = Ink, Font = NavFont };
        var heading = Copy(T(title).ToUpperInvariant(),13,Ink,true);
        heading.Location = new Point(headerHeight == 56 ? 24 : 44,(headerHeight-heading.PreferredHeight)/2);
        var close = Action("×",delegate { dialog.DialogResult = DialogResult.Cancel; });
        close.AccessibleName = T("Close window");
        close.AutoSize = false;
        close.MinimumSize = Size.Empty;
        close.SetBounds(width-58,(headerHeight-34)/2,34,34);
        dialog.Controls.AddRange(new Control[] {heading,close});
        if (headerHeight != 56) {
            var mark = Copy("//",13,Accent,true);
            mark.Location = new Point(23,heading.Top);
            dialog.Controls.Add(mark);
        }
        dialog.Paint += delegate(object sender,PaintEventArgs e) {
            using (var pen = new Pen(BorderColor)) {
                e.Graphics.DrawRectangle(pen,0,0,dialog.ClientSize.Width-1,dialog.ClientSize.Height-1);
                e.Graphics.DrawLine(pen,0,headerHeight-1,dialog.ClientSize.Width-1,headerHeight-1);
            }
        };
        return dialog;
    }

    RadioButton CatalogChoice(Form dialog,string title,string description,int y,bool enabled,List<RadioButton> siblings) {
        var tile = new Panel { BackColor = TileColor, Size = new Size(dialog.ClientSize.Width-48,66), Location = new Point(24,y) };
        Surface.Decorate(tile,3,BorderColor);
        var option = new RadioButton { Text = T(title), AutoSize = true, Enabled = enabled, Location = new Point(14,11) };
        var summary = Copy(description,9,Muted);
        summary.Location = new Point(32,34);
        tile.Controls.AddRange(new Control[] {option,summary});
        option.CheckedChanged += delegate {
            if (!option.Checked) return;
            foreach (var sibling in siblings) if (sibling != option) sibling.Checked = false;
        };
        tile.Click += delegate { if (option.Enabled) option.Checked = true; };
        summary.Click += delegate { if (option.Enabled) option.Checked = true; };
        dialog.Controls.Add(tile);
        return option;
    }

    Button CatalogDialogButtons(Form dialog,string primary) {
        var next = Action(primary,delegate { dialog.DialogResult = DialogResult.OK; },true);
        var cancel = Action("Cancel",delegate { dialog.DialogResult = DialogResult.Cancel; });
        int y = dialog.ClientSize.Height-60;
        next.AutoSize = cancel.AutoSize = false;
        next.SetBounds(dialog.ClientSize.Width-129,y,105,38);
        cancel.SetBounds(next.Left-109,y,101,38);
        dialog.Controls.AddRange(new Control[] {cancel,next});
        dialog.AcceptButton = next;
        dialog.CancelButton = cancel;
        return next;
    }

    const string BattlefieldVDownloadUrl = "https://www.ea.com/games/battlefield/battlefield-5";
    const string ColdWarDownloadUrl = "https://www.myairbridge.com/en/#!/transfer/LqVBvDMJBeZ/eu1";
    void ShowColdWarSetup(CatalogGame game) {
        bool downloadSelected;
        using (var dialog = CatalogDialog("Setup Black Ops Cold War · T9",520,330)) {
            var options = new List<RadioButton>();
            var existing = CatalogChoice(dialog,"I already have the game installed",
                "Select the regular T9 shortcut or Cold War executable.",66,true,options);
            options.Add(existing);
            var download = CatalogChoice(dialog,"Download the game",
                Offline ? "Unavailable in offline mode." : "Open the supplied 134.85 GB MyAirBridge archive.",142,!Offline,options);
            options.Add(download);
            existing.Checked = true;
            var note = Copy("Extract the archive first, then return here to link the installed game.",9,Muted);
            note.Location = new Point(26,220);
            dialog.Controls.Add(note);
            CatalogDialogButtons(dialog,"Continue");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            downloadSelected = download.Checked;
        }
        if (downloadSelected) {
            try { OpenTarget(ColdWarDownloadUrl); }
            catch (Exception ex) { Error("Could not open the Cold War download.",ex); }
            return;
        }
        using (var picker = CreateGamePicker(FindSteamInstall())) {
            picker.Title = "Select regular T9 shortcut or BlackOpsColdWar.exe";
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            LinkLocalGame(picker.FileName,FindSteamInstall());
        }
    }
    void ShowCatalogSetup(CatalogGame game) {
        if(game.Id=="mw2023"){ShowMwiiiArchiveSetup(game);return;}
        if(game.ComingSoon)return;
        if (game.CommunityNative) {ShowCommunitySetup(game);return;}
        if (game.Id == "tf2") {ShowNorthstarSetup(game);return;}

        if (game.ColdWar) { ShowColdWarSetup(game); return; }
        if (game.Id == "bf3") {ShowVeniceSetup(game);return;}
        if (game.Id == "mw2019") {ShowModernWarfareSetup(game);return;}
        if (game.Id == "swbf2") {ShowKyberSetup(game);return;}
        if (game.Id == "bf4") {ShowWarsawSetup(game);return;}
        if (game.Id == "bf1" || game.Id == "bfv") {ShowMarneSetup(game);return;}
        if (game.BattleCat) { ShowBattleCatInstall(game); return; }
        bool downloadSelected;
        using (var dialog = CatalogDialog(T("Setup") + " " + game.Title,520,292)) {
            var options = new List<RadioButton>();
            var existing = CatalogChoice(dialog,"I already have the game installed","Select the folder where the game is installed.",66,true,options);
            options.Add(existing);
            bool canDownload = game.DirectDownload && !Offline && CatalogDownload == null;
            var download = CatalogChoice(dialog,"Download the game",game.WorldWarII ? "Download Multiplayer and Zombies through PERSEUS."
                : !game.DirectDownload ? "A direct download source is unavailable."
                : Offline ? "Unavailable in offline mode." : CatalogDownload != null ? "An installation is already running."
                : "Download and install through PERSEUS.",142,canDownload,options);
            options.Add(download);
            existing.Checked = true;
            CatalogDialogButtons(dialog,"Continue");
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            downloadSelected = download.Checked;
        }
        if (downloadSelected) { ShowCatalogInstallOptions(game); return; }
        var steamWwii = game.WorldWarII ? ReadSteamInstallation("476620","s2_mp64_ship.exe") : null;
        using (var picker = new FolderBrowserDialog { Description = T("Select the folder where the game is installed."),
            ShowNewFolderButton = false, SelectedPath = game.ColdWar ? (FindSteamInstall() ?? "")
                : (steamWwii == null ? null : steamWwii.Folder) ?? CatalogFolder(game) }) {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            string folder = picker.SelectedPath;
            if (!CodExecutableVariants(game).Any(executable => File.Exists(Path.Combine(folder,executable)))) {
                Error("No supported game executable was found in that folder.",null);
                return;
            }
            if (game.ColdWar) LinkLocalGame(Path.Combine(folder,SteamGameExecutable),FindSteamInstall());
            else {
                StoreGamePlacement(game,folder,null);
                if (game.Clients.Length > 0 && !Offline && CatalogDownload == null)
                    StartCatalogDownload(game,folder,new string[0],true);
                ShowPage();
            }
        }
    }

    void ShowCatalogInstallOptions(CatalogGame game) {
        Func<string> destination;
        Func<string[]> selection;
        bool back = false;
        using (var dialog = CreateInstallOptions(game,out destination,out selection))
        using (var shade = new InstallBackdrop(Bounds)) {
            shade.Show(this);
            var result = dialog.ShowDialog(shade);
            back = result == DialogResult.Retry;
            if (result == DialogResult.OK)
                StartCatalogDownload(game,destination(),selection());
        }
        if (back) ShowCatalogSetup(game);
    }

    Panel InstallBox(int y,int height) {
        var box = new SettingsTile(Tactical,Dark,NavyDark,true) {
            BackColor = TileColor, Location = new Point(24,y), Size = new Size(472,height)
        };
        Surface.Decorate(box,Tactical ? 3 : 9,BorderColor);
        return box;
    }

    Label InstallCaption(string title,int x,int y) {
        var label = Copy(title,9,Muted,true);
        label.BackColor = Color.Transparent;
        label.Location = new Point(x,y);
        return label;
    }

    Label InstallValue(Color color,int x,int y,int width) {
        var label = Copy("",9,color,true);
        label.BackColor = Color.Transparent;
        label.AutoSize = false;
        label.TextAlign = ContentAlignment.MiddleRight;
        label.SetBounds(x,y,width,24);
        return label;
    }

    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    class WindowsOpenDialog {}

    // Methods follow the native IFileDialog vtable order.
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface WindowsFileDialog {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint count,IntPtr types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(IntPtr events,out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(WindowsShellItem item);
        void SetFolder(WindowsShellItem item);
        void GetFolder(out WindowsShellItem item);
        void GetCurrentSelection(out WindowsShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName(out IntPtr name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out WindowsShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface WindowsShellItem {
        void BindToHandler(IntPtr context,ref Guid handler,ref Guid interfaceId,out IntPtr result);
        void GetParent(out WindowsShellItem parent);
        void GetDisplayName(uint format,out IntPtr name);
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid interfaceId,out WindowsShellItem item);

    static string SelectWindowsInstallFolder(Form owner,string title,string suggested) {
        const uint pickFolders = 0x20, forceFileSystem = 0x40, pathMustExist = 0x800;
        const uint fileSystemPath = 0x80058000;
        const int cancelled = unchecked((int)0x800704C7);
        var picker = (WindowsFileDialog)new WindowsOpenDialog();
        WindowsShellItem start = null, selection = null;
        IntPtr path = IntPtr.Zero;
        try {
            uint options;
            picker.GetOptions(out options);
            picker.SetOptions(options | pickFolders | forceFileSystem | pathMustExist);
            picker.SetTitle(title);
            while (!String.IsNullOrEmpty(suggested) && !Directory.Exists(suggested))
                suggested = Path.GetDirectoryName(suggested);
            if (!String.IsNullOrEmpty(suggested)) {
                Guid shellItemId = typeof(WindowsShellItem).GUID;
                if (SHCreateItemFromParsingName(suggested,IntPtr.Zero,ref shellItemId,out start) >= 0)
                    picker.SetFolder(start);
            }
            int result = picker.Show(owner.Handle);
            if (result == cancelled) return null;
            Marshal.ThrowExceptionForHR(result);
            picker.GetResult(out selection);
            selection.GetDisplayName(fileSystemPath,out path);
            return Marshal.PtrToStringUni(path);
        } finally {
            Marshal.FreeCoTaskMem(path);
            if (selection != null) Marshal.ReleaseComObject(selection);
            if (start != null) Marshal.ReleaseComObject(start);
            Marshal.ReleaseComObject(picker);
        }
    }


    Form CreateInstallOptions(CatalogGame game,out Func<string> destination,out Func<string[]> selectedComponents) {
        var available = game.BattleCat ? new[] {
            new BlackOpsIIInstaller.InstallComponent { Id="base",Label="Base Game (XDefiant Season 3)",Required=true,Visible=true,Size=XDefiantInstaller.ArchiveSize },
            new BlackOpsIIInstaller.InstallComponent { Id="battlecat",Label="BattleCat Client",Required=true,Visible=true,Size=BattleCatInstaller.PackageSize }
        } : BlackOpsIIInstaller.GetComponents(game.Id).Where(component => component.Visible).ToArray();
        int componentHeight = 16 + 42*available.Length;
        int infoTop = 252 + componentHeight;
        var dialog = CatalogDialog(T("Installation") + " - " + game.Title,520,infoTop+185,76);

        var locationBox = InstallBox(99,93);
        var path = new TextBox { ReadOnly = true, ForeColor = Ink,
            Name = game.BattleCat ? "BattleCatInstallPath" : "InstallPath",AccessibleName = T("Install location") };
        SetFriendsHint(path,"Choose where to install the game");
        var frame = FrameInput(path,335);
        frame.SetBounds(15,39,335,39);
        var browse = Action("Browse",delegate {
            string suggested = String.IsNullOrEmpty(path.Text) ? CatalogFolder(game) : path.Text;
            string folder;
            try { folder = SelectWindowsInstallFolder(dialog,T("Install location"),suggested); }
            catch (COMException ex) { Error(T("Could not open the folder picker."),ex); return; }
            if (folder == null) return;
            string selected = folder.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string name = game.Title.Replace(":","");
            bool existingHorizonBase = (game.Horizon && File.Exists(Path.Combine(folder,"h1_mp64_ship.exe"))) ||
                (game.BattleCat && File.Exists(Path.Combine(folder,"XDefiant.exe")));
            path.Text = existingHorizonBase || String.Equals(Path.GetFileName(selected),name,StringComparison.OrdinalIgnoreCase)
                ? folder : Path.Combine(folder,name);
        },true);
        browse.AutoSize = false;
        browse.MinimumSize = Size.Empty;
        browse.SetBounds(360,39,96,39);
        locationBox.Controls.AddRange(new Control[] {InstallCaption("Install location",15,14),frame,browse});

        var components = InstallBox(229,componentHeight);
        var choices = new List<CheckBox>();
        foreach (var component in available) {
            bool unavailable = game.WorldWarII && component.Id == "sp";
            var row = new Panel { BackColor = TileColor, Location = new Point(9,8+choices.Count*42), Size = new Size(454,39) };
            var choice = new InstallComponentChoice(Accent,Ink,component.Required ? T("Required").ToUpperInvariant() : null) {
                Text = T(component.Label) + (unavailable ? " · " + T("Unavailable") : ""), Tag = component.Id, Font = NavFont,
                FitTitle = game.Horizon || game.BattleCat,
                AccessibleName = T(component.Label) + (component.Required ? " · " + T("Required") : ""),
                Checked = !unavailable && (component.Required || component.DefaultEnabled || BlackOpsIIInstaller.IsInstalled(path.Text,component.Id)),
                Enabled = !component.Required && !unavailable, Bounds = new Rectangle(9,0,341,39), BackColor = TileColor
            };
            var size = InstallValue(Accent,349,7,91);
            size.Tag = component.Id;
            size.Text = InstallSize(component.Size);
            choices.Add(choice);
            row.Controls.AddRange(new Control[] {choice,size});
            components.Controls.Add(row);
        }
        Func<string[]> selection = () => choices.Where(choice => choice.Checked).Select(choice => (string)choice.Tag).ToArray();
        var info = InstallBox(infoTop+25,94);
        var toDownload = InstallValue(Ink,240,18,214);
        var free = InstallValue(Ink,240,51,214);
        info.Controls.AddRange(new Control[] {
            InstallCaption("To download",16,21),toDownload,InstallCaption("Available space",16,54),free
        });
        info.Paint += delegate(object sender,PaintEventArgs e) {
            using (var separator = new Pen(BorderColor)) e.Graphics.DrawLine(separator,16,46,info.Width-17,46);
        };
        Action updateEstimate = delegate {
            long size = game.BattleCat ? XDefiantInstaller.DownloadSize(path.Text) : BlackOpsIIInstaller.GetSize(game.Id,game.Clients,selection());
            if (game.BattleCat) foreach (Control row in components.Controls) {
                var baseSize = row.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag,"base"));
                if (baseSize != null) baseSize.Text = XDefiantInstaller.HasGame(path.Text) ? "Installed" : InstallSize(XDefiantInstaller.ArchiveSize);
            }
            long space = 0;
            try { space = new DriveInfo(Path.GetPathRoot(path.Text)).AvailableFreeSpace; }
            catch (IOException) {} catch (ArgumentException) {}
            toDownload.Text = InstallSize(size);
            free.Text = path.Text.Length == 0 ? "—" : InstallSize(space);
        };
        foreach (var choice in choices) choice.CheckedChanged += delegate { updateEstimate(); };
        path.TextChanged += delegate { updateEstimate(); };
        updateEstimate();
        dialog.Controls.AddRange(new Control[] {locationBox,InstallCaption("Manage Install",24,203),components,
            InstallCaption("Download info",24,infoTop),info});
        var install = CatalogDialogButtons(dialog,"Install");
        var back = Action("Back",delegate { dialog.DialogResult = DialogResult.Retry; });
        back.AutoSize = false;
        back.SetBounds(24,install.Top+7,96,39);
        dialog.Controls.Add(back);
        install.Enabled = false;
        path.TextChanged += delegate {
            install.Enabled = !String.IsNullOrWhiteSpace(path.Text);
            ((LauncherButton)install).Primary = install.Enabled;
            install.BackColor = install.Enabled ? Accent : NeutralButton;
            install.ForeColor = install.Enabled ? (Tactical ? Base : Color.White) : Muted;
        };
        ((LauncherButton)install).Primary = false;
        install.BackColor = NeutralButton;
        install.ForeColor = Muted;
        install.Top += 7;
        ((Button)dialog.CancelButton).Top += 7;
        destination = () => path.Text;
        selectedComponents = selection;
        return dialog;
    }

    string InstallSize(long bytes) { return (bytes/1073741824d).ToString("N2",InterfaceCulture) + " GiB"; }

    async void StartCatalogDownload(CatalogGame game,string destination,string[] components,bool clientsOnly = false,int launchMode = -1) {
        if (CatalogDownload != null || Offline) return;
        var cancel = new CancellationTokenSource();
        CatalogDownload = cancel;
        CatalogRetry = null;
        CatalogDownloadId = game.Id;
        ShowDownloadBar();
        CatalogDownloadStatus.Text = game.Title;
        CatalogDownloadCancel.Text = T("Cancel");
        CatalogDownloadCancel.Enabled = true;
        CatalogDownloadPause.Text = T("Pause");
        CatalogDownloadPause.Enabled = true;
        CatalogDownloadPause.Show();
        CatalogDownloadMeter.Fraction = 0;
        CatalogDownloadMeter.Invalidate();
        CatalogDownloadPercent.Text = "0%";
        bool completed = false;
        try {
            while (true) {
                cancel.Token.ThrowIfCancellationRequested();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                long previousBytes = 0, previousSample = 0;
                double speed = 0;
                using (var transfer = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token)) {
                    CatalogTransfer = transfer;
                    var progress = new Progress<BlackOpsIIInstaller.InstallProgress>(value => {
                        if (IsDisposed || CatalogTransfer != transfer || CatalogResume != null) return;
                        double fraction = value.Fraction ?? (value.TotalBytes == 0 ? 0 : (double)value.ReadyBytes / value.TotalBytes);
                        long now = clock.ElapsedMilliseconds;
                        if (now - previousSample >= 750) {
                            double instantaneous = (value.NetworkBytes - previousBytes) * 1000d / (now - previousSample);
                            speed = speed == 0 ? instantaneous : .7 * speed + .3 * instantaneous;
                            previousSample = now;
                            previousBytes = value.NetworkBytes;
                        }
                        CatalogDownloadMeter.Fraction = fraction;
                        CatalogDownloadMeter.Invalidate();
                        CatalogDownloadPercent.Text = fraction > 0 && fraction < .0001 ? "<0.01%"
                            : fraction.ToString(fraction < .01 ? "P2" : "P1",InterfaceCulture);
                        CatalogDownloadStatus.Text = String.Format(InterfaceCulture,"{0}  ·  {1:N0}/{2:N0}  ·  {3} / {4}  ·  {5}/s  ·  {6}",
                            game.Title,value.ReadyFiles,value.TotalFiles,TransferSize(value.ReadyBytes),TransferSize(value.TotalBytes),
                            TransferSize(speed),value.Path);
                        if (game.CommunityNative || game.BattleCat || game.Id == "tf2" || game.Id == "bf3" || game.Id == "bf4" || game.Id == "bf1" || game.Id == "bfv" || game.Id == "mw2019") CatalogDownloadStatus.Text = game.Title + "  ·  " + value.Path;
                    });
                    try {
                        if (game.CommunityNative) await CommunityClientInstaller.Install(game.Id,destination,progress,transfer.Token);
                        else if (game.Id == "tf2") await NorthstarInstaller.Install(destination,progress,transfer.Token);
                        else if (game.Id == "mw2019") await ModernWarfareInstaller.Install(destination,progress,transfer.Token);
                        else if (game.Id == "swbf2") await KyberInstaller.Install(destination,progress,transfer.Token);
                        else if (game.Id == "bf1" || game.Id == "bfv") await MarneInstaller.Install(destination,progress,transfer.Token,game.Id);
                        else if (game.Id == "bf4") await WarsawRevampedInstaller.Install(destination,progress,transfer.Token);
                        else if (game.Id == "bf3") await VeniceUnleashedInstaller.Install(destination,progress,transfer.Token);
                        else if (game.BattleCat) await XDefiantInstaller.Install(destination,progress,transfer.Token);
                        else if (ManagedCod(game)) {
                            EnsureCodStopped(game);
                            if (!clientsOnly) await BlackOpsIIInstaller.Install(destination,game.Id,new string[0],components,progress,transfer.Token,false);
                            await BlackOpsIIInstaller.VerifyCurrentClients(destination,game.Id,game.Clients,progress,transfer.Token);
                        }
                        else await BlackOpsIIInstaller.Install(destination,game.Id,game.Clients,components,progress,transfer.Token,clientsOnly);
                        break;
                    } catch (OperationCanceledException) {
                        if (cancel.IsCancellationRequested || CatalogResume == null) throw;
                    } finally {
                        CatalogTransfer = null;
                    }
                }
                if (!IsDisposed) {
                    CatalogDownloadStatus.Text = game.Title + "  ·  " + T("Installation paused");
                    CatalogDownloadPause.Text = T("Resume");
                    CatalogDownloadPause.Enabled = true;
                }
                await CatalogResume.Task;
                CatalogResume = null;
                if (!IsDisposed) {
                    CatalogDownloadPause.Text = T("Pause");
                    CatalogDownloadPause.Enabled = true;
                }
            }
            if (!IsDisposed) {
                if (game.BattleCat) BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName);
                // S2x is installed and launched directly; no Cod Reloaded wrapper.
                StoreGamePlacement(game,destination,null);
                if (game.Id == "swbf2") StartKyber(game);
                if (game.Id == "bf1" || game.Id == "bfv") StartMarne(game);
                CatalogDownloadMeter.Fraction = 1;
                CatalogDownloadMeter.Invalidate();
                CatalogDownloadPercent.Text = "100%";
                CatalogDownloadStatus.Text = game.Title + "  ·  " + T("Installation complete");
                completed = true;
            }
        } catch (OperationCanceledException) {
            if (!IsDisposed) CatalogDownloadStatus.Text = game.Title + "  ·  " + T("Installation cancelled");
        } catch (Exception ex) {
            if (!IsDisposed) {
                CatalogDownloadStatus.Text = game.Title + "  ·  " + T("Installation failed");
                CatalogRetry = delegate { StartCatalogDownload(game,destination,components,clientsOnly,launchMode); };
                Error("Installation failed",ex);
            }
        } finally {
            CatalogDownload = null;
            CatalogResume = null;
            CatalogDownloadId = null;
            cancel.Dispose();
            if (!IsDisposed) {
                CatalogDownloadCancel.Text = T("Close");
                CatalogDownloadCancel.Enabled = true;
                if (CatalogRetry == null) CatalogDownloadPause.Hide();
                else {
                    CatalogDownloadPause.Text = T("Retry");
                    CatalogDownloadPause.Enabled = true;
                    CatalogDownloadPause.Show();
                }
                ShowPage();
            }
        }
        if (completed && launchMode >= 0 && !IsDisposed) StartCatalogMode(game,launchMode,true);
    }

    void CancelCatalogDownload() {
        CatalogDownloadCancel.Enabled = false;
        CatalogDownloadPause.Enabled = false;
        CatalogDownload.Cancel();
        if (CatalogResume != null) CatalogResume.TrySetResult(false);
    }

    string TransferSize(double bytes) {
        if (bytes >= 1073741824) return (bytes/1073741824).ToString("N2",InterfaceCulture) + " GiB";
        if (bytes >= 1048576) return (bytes/1048576).ToString("N1",InterfaceCulture) + " MiB";
        return (bytes/1024).ToString("N0",InterfaceCulture) + " KiB";
    }

    void ShowDownloadBar() {
        if (CatalogDownloadBar == null) {
            CatalogDownloadBar = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Card };
            CatalogDownloadMeter = new DownloadMeter { ForeColor = Accent, BackColor = BorderColor, Height = 7 };
            CatalogDownloadStatus = Copy("",10,Ink);
            CatalogDownloadStatus.AutoSize = false;
            CatalogDownloadStatus.AutoEllipsis = true;
            CatalogDownloadPercent = Copy("",10,Accent,true);
            CatalogDownloadCancel = Action("Cancel",delegate {
                if (CatalogDownload == null) { CatalogRetry = null; CatalogDownloadBar.Hide(); Fit(); }
                else CancelCatalogDownload();
            });
            CatalogDownloadPause = Action("Pause",delegate {
                if (CatalogRetry != null) {
                    CatalogRetry();
                    return;
                }
                CatalogDownloadPause.Enabled = false;
                if (CatalogResume != null) CatalogResume.TrySetResult(true);
                else if (CatalogTransfer != null) {
                    CatalogResume = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    CatalogDownloadStatus.Text = T("Pausing download…");
                    CatalogTransfer.Cancel();
                }
            });
            CatalogDownloadCancel.AutoSize = false;
            CatalogDownloadPause.AutoSize = false;
            CatalogDownloadBar.Controls.AddRange(new Control[] {CatalogDownloadStatus,CatalogDownloadMeter,CatalogDownloadPercent,CatalogDownloadPause,CatalogDownloadCancel});
            CatalogDownloadBar.Resize += delegate {
                int width = CatalogDownloadBar.ClientSize.Width;
                CatalogDownloadCancel.SetBounds(width-105,12,90,37);
                CatalogDownloadPause.SetBounds(width-203,12,90,37);
                CatalogDownloadPercent.Location = new Point(width-274,20);
                int meterWidth = Math.Max(65,Math.Min(285,width/5));
                CatalogDownloadMeter.SetBounds(width-282-meterWidth,26,meterWidth,7);
                CatalogDownloadStatus.SetBounds(23,20,Math.Max(40,width-meterWidth-322),25);
            };
            Controls.Add(CatalogDownloadBar);
            FormClosing += delegate { if (CatalogDownload != null) CancelCatalogDownload(); };
        }
        CatalogDownloadBar.Show();
        CatalogDownloadBar.SendToBack();
        Fit();
    }

    void ShowLibrary() {
        Pages.Controls.Add(PageHeading("Library"));
        Pages.Controls.Add(Copy("Browse games available in PERSEUS.",10,Muted));
        var results = LauncherCatalog.Where(game => (LibraryFilter == 0 || CatalogReady(game) == (LibraryFilter == 1)) &&
            game.Title.IndexOf(LibraryQuery,StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        int installed = LauncherCatalog.Count(CatalogReady);
        int[] counts = {LauncherCatalog.Length,installed,LauncherCatalog.Length-installed};
        string[] names = {"All","Installed","Not installed"};
        var tabs = Row();
        tabs.Margin = new Padding(0,10,0,0);
        for (int i=0;i<names.Length;i++) {
            int index = i;
            bool selected = LibraryFilter == i;
            var tab = Action(T(names[i]) + " (" + counts[i] + ")",delegate {
                if (LibraryFilter == index) return;
                LibraryFilter = index;
                ShowPage();
            },selected);
            tab.AccessibleName = T(names[i]);
            tabs.Controls.Add(tab);
        }
        var search = new TextBox { ForeColor = Ink, Text = LibraryQuery, AccessibleName = T("Search games") };
        SetFriendsHint(search,"Search games");
        var searchFrame = FrameInput(search,245);
        tabs.Controls.Add(searchFrame);
        search.KeyDown += delegate(object sender,KeyEventArgs e) {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            LibraryQuery = search.Text.Trim();
            ShowPage();
        };
        var clear = HubChip("Clear",delegate { LibraryQuery = ""; ShowPage(); },62);
        if (LibraryQuery.Length > 0) tabs.Controls.Add(clear);
        Pages.Controls.Add(tabs);
        if (results.Length > 0) Pages.Controls.Add(CatalogGrid(results,true));
        else Pages.Controls.Add(Copy("No games in this view.",10,Muted));
        StartPlayerCountPolling();
    }

    int LibraryFilter;
    string LibraryQuery = "";

    static string CatalogClientLabel(CatalogGame game) {
        switch(game.Id) {
            case "cod1": return "CoDExtended";
            case "coduo": return "CoD: United Offensive";
            case "halo2": return "Project Cartographer";
            case "bfbc2": return "Project Rome";
            case "cod2": return "CoD2x";
            case "cod4": return "CoD4x / IW3SP-Mod";
            case "waw": return "Plutonium T4";
            case "mw2r": return "H2-Mod";
            case "mw2": return "IW4x";
            case "bo1": return "Plutonium T5";
            case "bf3": return "Venice Unleashed";
            case "mw3": return "Plutonium IW5 / IW5-Mod";
            case "bo2": return "Plutonium T6 / T6SP-Mod";
            case "bf4": return "Warsaw Revamped";
            case "ghosts": return "IW6x";
            case "aw": return "S1x";
            case "bo3": return "BOIII";
            case "bf1": return "MARNE / DISPATCH";
            case "tf2": return "Northstar";
            case "bfv": return "TONGA / DISPATCH";
            case "iw": return "IW7-Mod";
            case "mwr": return "H1-Mod";
            case "ww2": return "S2x";
            case "mw2019": return "CoD Reloaded";
            case "swbf2": return "KYBER";
            case "bo4": return "Project BO4";
            case "hmw": return "HorizonMW";
            case "xdefiant": return "BattleCat";
            case "cw": return "T9";
            case "mw2023": return "Lumen";
            default: return "Coming soon";
        }
    }
    Panel CatalogGrid(IEnumerable<CatalogGame> games,bool counts = false) {
        var grid = new Panel { Height = 330, Margin = new Padding(0,18,0,0), Tag = counts ? "Library grid" : null };
        foreach (var game in games) {
            var entry = game;
            var cover = LibraryCard(entry.Cover,entry.Title,CatalogActionLabel(entry,CatalogReady(entry)),Point.Empty,delegate { CatalogActivate(entry); });
            UpdateCatalogAction(cover.Controls.OfType<Button>().Single(),entry);
            bool ready = CatalogReady(entry);
            if (ready || entry.Id=="mw2023") {
                cover.Cursor = Cursors.Hand;
                cover.Click += delegate { OpenGamePage(entry); };
                cover.Controls.OfType<Label>().Single().Click += delegate { OpenGamePage(entry); };
            }
            if (counts) {
                var button = cover.Controls.OfType<LauncherButton>().Single();
                if (button.Enabled) button.UppercaseLabel = true;
                if (ready) {
                    button.Primary = false;
                    button.BackColor = Color.FromArgb(21,63,42);
                    button.ForeColor = Color.White;
                }
                cover.Controls.OfType<Label>().Single().Tag="Game title";
                var client=Copy(CatalogClientLabel(entry).ToUpperInvariant(),7,Color.White,true);
                client.Tag="Game client";client.AutoSize=false;client.AutoEllipsis=true;
                client.BackColor=Color.FromArgb(88,55,55,55);client.Padding=new Padding(5,2,5,2);
                client.AccessibleName=entry.Title+" client: "+CatalogClientLabel(entry);
                if(ready)client.Click+=delegate {OpenGamePage(entry);};
                cover.Controls.Add(client);
                AddPlayerBadges(cover,entry);
            }
            grid.Controls.Add(cover);
        }
        grid.Resize += delegate {
            int gap = counts ? 19 : 18;
            int columns = counts ? Math.Min(8,Math.Max(1,(grid.Width+gap)/173)) : Math.Max(1,(grid.Width+gap)/238);
            int tileWidth = counts ? Math.Min(223,Math.Max(145,(grid.Width-(columns-1)*gap)/columns)) : 220;
            int tileHeight = counts ? (int)Math.Round(tileWidth*1.5) : 330;
            for (int i = 0; i < grid.Controls.Count; i++) {
                Control card = grid.Controls[i];
                card.SetBounds((i%columns)*(tileWidth+gap),(i/columns)*(tileHeight+gap),tileWidth,tileHeight);
                if (!counts) continue;
                card.Controls.OfType<Button>().Single().SetBounds(13,tileHeight-52,tileWidth-26,38);
                var caption = card.Controls.OfType<Label>().Single(label=>Equals(label.Tag,"Game title"));
                int captionHeight = Math.Max(42,Math.Min(64,TextRenderer.MeasureText(caption.Text,caption.Font,
                    new Size(tileWidth-26,Int32.MaxValue),TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height));
                var client=card.Controls.OfType<Label>().Single(label=>Equals(label.Tag,"Game client"));
                client.SetBounds(13,tileHeight-78,tileWidth-26,20);
                caption.SetBounds(13,client.Top-4-captionHeight,tileWidth-26,captionHeight);
            }
            int height = grid.Controls.Count == 0 ? 0 : grid.Controls[grid.Controls.Count-1].Bottom;
            if (grid.Height != height) grid.Height = height;
        };
        return grid;
    }

    void ShowLaunch() {
        var game = LauncherCatalog[FeaturedGame];
        var banner = new WallpaperPanel(game.FeaturedArtwork);
        banner.Height = 380;
        banner.Margin = new Padding(0,0,0,23);
        banner.Showcase = true;
        var kicker = Copy(T("Featured").ToUpperInvariant(),10,Accent,true);
        var title = new PictureBox { Image = game.FeaturedLogo, SizeMode = PictureBoxSizeMode.Zoom,
            AccessibleName = game.Title, BackColor = Color.Transparent, Location = new Point(36,116), Size = new Size(420,126) };
        var textTitle = Copy(game.Title,26,Color.White,true);
        textTitle.BackColor = Color.Transparent;
        textTitle.Location = new Point(36,146);
        var summary = Copy(FeaturedDescription(game),10,Color.White);
        Action fitLogo = delegate {
            title.Visible = title.Image != null;
            textTitle.Visible = title.Image == null;
            textTitle.MaximumSize = new Size(Math.Max(120,banner.Width-76),0);
            if (title.Image == null) return;
            int naturalWidth = (int)Math.Round(126d*title.Image.Width/title.Image.Height);
            title.Width = Math.Min(naturalWidth,Math.Min(420,Math.Max(120,banner.Width-76)));
        };
        kicker.BackColor = summary.BackColor = Color.Transparent;
        kicker.Location = new Point(36,89);
        summary.Location = new Point(36,253);
        summary.AutoSize = false;
        HomeAction = Action(CatalogActionLabel(game,CatalogReady(game)),delegate { CatalogActivate(LauncherCatalog[FeaturedGame]); },true);
        HomeAction.AutoSize = false;
        HomeAction.Size = new Size(158,46);
        ((LauncherButton)HomeAction).Chamfer = Tactical;
        UpdateCatalogAction(HomeAction,game);
        var strip = Color.FromArgb(13,14,14);
        var dots = new FlowLayoutPanel { Width = LauncherCatalog.Length*17+12, Height = 24,
            Margin = Padding.Empty, Padding = new Padding(6,0,6,0), BackColor = strip, WrapContents = false };
        using (var outline = Surface.Outline(dots.ClientRectangle,12)) dots.Region = new Region(outline);
        var rotation = new System.Windows.Forms.Timer { Interval = 3000 };
        Action<int> selectSlide = index => {
            FeaturedGame = index;
            var selected = LauncherCatalog[index];
            banner.SetArtwork(selected.FeaturedArtwork);
            title.Image = selected.FeaturedLogo;
            title.AccessibleName = selected.Title;
            textTitle.Text = selected.Title;
            fitLogo();
            summary.Text = T(FeaturedDescription(selected));
            UpdateCatalogAction(HomeAction,selected);
            foreach (FeaturedDot dot in dots.Controls) {
                dot.SelectedSlide = (int)dot.Tag == index;
                dot.Invalidate();
            }
        };
        for (int i = 0; i < LauncherCatalog.Length; i++) {
            int index = i;
            var dot = new FeaturedDot(Accent) { Tag = index, AccessibleName = LauncherCatalog[index].Title, BackColor = strip,
                SelectedSlide = index == FeaturedGame };
            NavigationHints.SetToolTip(dot,LauncherCatalog[index].Title);
            dot.Click += delegate {
                selectSlide(index);
                if (rotation.Enabled) { rotation.Stop(); rotation.Start(); }
            };
            dots.Controls.Add(dot);
        }
        rotation.Tick += delegate {
            if (RenderedPage == "Launch" && Form.ActiveForm == this && WindowState != FormWindowState.Minimized &&
                !banner.ClientRectangle.Contains(banner.PointToClient(Cursor.Position)))
                selectSlide((FeaturedGame + 1) % LauncherCatalog.Length);
        };
        banner.Disposed += delegate { rotation.Dispose(); };
        if (!Data.ReduceMotion) rotation.Start();
        banner.Controls.AddRange(new Control[] {kicker,title,textTitle,summary,HomeAction,dots});
        fitLogo();
        banner.Resize += delegate {
            fitLogo();
            summary.Size = new Size(Math.Min(507,Math.Max(208,banner.Width-230)),76);
            HomeAction.Location = new Point(banner.Width-HomeAction.Width-32,banner.Height-81);
            dots.Location = new Point((banner.Width-dots.Width)/2,banner.Height-34);
        };
        Pages.Controls.Add(banner);
        Pages.Controls.Add(PageHeading("Ready to play"));
        var ready = LauncherCatalog.Where(CatalogReady).ToArray();
        if (ready.Length == 0) Pages.Controls.Add(Copy("Games appear here after setup.",10,Muted));
        else Pages.Controls.Add(CatalogGrid(ready));
        AddHomeWelcome();
        RenderedReady = ready.Select(entry => entry.Id).ToArray();
    }

    void AddHomeWelcome() {
        var heading = PageHeading("Welcome to PERSEUS");
        heading.Margin = new Padding(0,28,0,8);
        Pages.Controls.Add(heading);
        var card = new SettingsTile(Tactical,Dark,NavyDark,true) { BackColor = Card, Height = 79 };
        Surface.Decorate(card,Tactical ? 3 : 12,BorderColor);
        const string welcome = "Welcome to Perseus! Your one-stop launcher for Call of Duty community clients. Install, update, and play supported clients all from one place. Head to the Library tab to browse every available client and start playing. Need a hand? Click the ? next to Settings at the bottom of the sidebar or check out our docs.";
        const string affiliations = "This launcher is not affiliated with or endorsed by IW4x, Plutonium, AlterWare, Aurora, HorizonMW, CoD4x Project, IW3x, IW3SP-Mod, CoDExtended, T6SP-Mod, H2-Mod, or Project BO4. Please do not contact the original client maintainers with support requests regarding this launcher.";
        var copy = new LinkLabel {
            Text = welcome, Font = new Font("Segoe UI",10), ForeColor = Muted, BackColor = Color.Transparent,
            AutoSize = false, UseCompatibleTextRendering = true, LinkColor = Accent, ActiveLinkColor = Ink,
            VisitedLinkColor = Accent, LinkBehavior = LinkBehavior.AlwaysUnderline
        };
        copy.Links.Clear();
        copy.Links.Add(welcome.IndexOf("Library",StringComparison.Ordinal),"Library".Length,"Library");
        var support = copy.Links.Add(welcome.IndexOf("? next",StringComparison.Ordinal),1,"Help");
        support.Description = T("Support");
        copy.Links.Add(welcome.IndexOf("Settings",StringComparison.Ordinal),"Settings".Length,"Settings");
        copy.LinkClicked += delegate(object sender,LinkLabelLinkClickedEventArgs e) {
            NavigateToPage((string)e.Link.LinkData);
        };
        var note = Copy(affiliations,9,Muted);
        note.BackColor = Color.Transparent;
        note.AutoSize = false;
        var divider = new Panel { BackColor = BorderColor };
        card.Controls.AddRange(new Control[] {copy,divider,note});
        Action layout = delegate {
            int width = Math.Max(1,card.Width-42);
            int copyHeight = copy.GetPreferredSize(new Size(width,0)).Height + 4;
            int noteHeight = TextRenderer.MeasureText(affiliations,note.Font,new Size(width,0),TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 5;
            copy.SetBounds(21,18,width,copyHeight);
            divider.SetBounds(21,copy.Bottom + 7,width,1);
            note.SetBounds(21,divider.Bottom + 9,width,noteHeight);
            card.Height = note.Bottom + 15;
        };
        card.Resize += delegate { layout(); };
        card.Paint += delegate(object sender,PaintEventArgs e) {
            using (var line = new Pen(Accent,2)) e.Graphics.DrawLine(line,1,1,card.Width-2,1);
        };
        Pages.Controls.Add(card);
    }

    string[] RenderedReady = new string[0];

    static string FeaturedDescription(CatalogGame game) {
        switch (game.Id) {
            case "cod1": return "Play the original Call of Duty through American, British, and Soviet campaigns, or browse classic multiplayer servers.";
            case "coduo": return "Expand the original Call of Duty with new World War II campaigns and vehicle-based multiplayer.";
            case "halo2": return "Return as the Master Chief and Arbiter, then join Halo 2 community multiplayer and custom maps with Project Cartographer.";
            case "bfbc2": return "Join explosive squad battles with destructible environments and classic Bad Company 2 multiplayer through Project Rome.";
            case "cod2": return "Follow American, British, and Soviet soldiers through World War II, then join classic multiplayer with CoD2x.";
            case "cod4": return "Play the Modern Warfare campaign with IW3SP-Mod or join multiplayer servers with IW3x.";
            case "waw": return "Fight across the Pacific and Eastern Front, then play multiplayer or the original Zombies with Plutonium.";
            case "mw2": return "Return to Task Force 141 in the campaign or join multiplayer with IW4x.";
            case "bo1": return "Follow a Cold War covert operation and play classic multiplayer or Zombies with Plutonium.";
            case "mw3": return "Finish the Modern Warfare trilogy in the campaign or join multiplayer with Plutonium.";
            case "bo2": return "Play the campaign with T6SP-Mod, or open multiplayer and Zombies through Plutonium.";
            case "ghosts": return "Play the Ghosts campaign or join multiplayer through IW6x.";
            case "aw": return "Use exoskeleton abilities in the campaign, multiplayer, Survival, and Exo Zombies through S1x.";
            case "bo3": return "Play the Black Ops III campaign, multiplayer, and Zombies with the BOIII community client.";
            case "mwr": return "Play the remastered Modern Warfare campaign and Multiplayer with H1-Mod.";
            case "ww2": return "Play World War II Multiplayer and Zombies with S2x, and browse community servers through CB Servers.";
            case "hmw": return "Play community multiplayer on the Modern Warfare Remastered engine with HorizonMW.";
            case "mw2r": return "Experience the Modern Warfare 2 campaign remastered with H2-Mod.";
            case "iw": return "Take the fight into space in the campaign, then play multiplayer or Zombies with IW7-Mod.";
            case "bo4": return "Play Multiplayer, Zombies, and Blackout through the Project BO4 community client.";
            case "mw2019": return "Experience intense modern combat, iconic multiplayer maps, and large-scale Warzone battles.";
            case "mw2023": return "Launch Modern Warfare III (2023) through your installed Lumen client. Link an existing installation or download the game from the supplied GoFile page and let PERSEUS extract the game and client. Radmin VPN is required for the LAN workflow; first-time network joining remains manual.";
            case "vanguard": return "Fight across World War II in the campaign, then play Multiplayer or Zombies.";
            case "swbf2": return "Fight across all three STAR WARS eras in the campaign, or join large-scale multiplayer battles.";
            case "bfv": return "Fight across World War II with large-scale battles, iconic vehicles, and squad-based multiplayer.";
            case "bf1": return "Fight across World War I in the campaign, or join community multiplayer through MARNE.";
            case "tf2": return "Master fast-paced Pilot combat and powerful Titans on Titanfall 2 community servers with Northstar.";
            case "bf4": return "Play Battlefield 4 on community servers through Warsaw Revamped, with support for custom mods and AI soldiers.";
            case "bf3": return "Play the campaign, then fight across large-scale multiplayer maps with infantry, vehicles, and aircraft.";
            case "xdefiant": return "Play fast-paced, faction-based multiplayer on community servers with BattleCat.";
            default: return "Uncover a Cold War conspiracy in the campaign, then play multiplayer or Zombies.";
        }
    }

    void ShowInstall() {
        Pages.Controls.Add(PageHeading("Install"));
        var setup = SettingsSection("Game content");
        foreach (var game in LauncherCatalog) {
            var entry = game;
            string detail = entry.ColdWar ? GameLinkDescription() : CatalogReady(entry) ? CatalogFolder(entry)
                : T(entry.DirectDownload || entry.BattleCat ? "Select an existing installation or download the game."
                    : "Select the folder where the game is installed.");
            var action = Action(entry.DirectDownload || entry.WorldWarII || entry.BattleCat ? "Setup" : "Link installed game",
                delegate { ShowCatalogSetup(entry); },entry.DirectDownload || entry.WorldWarII || entry.BattleCat || entry.Id == "bf3" || entry.Id == "bf4" || entry.Id == "bf1" || entry.Id == "bfv" || entry.Id == "swbf2" || entry.Id == "mw2019");
            var description = SettingRow(setup,entry.Title,detail,action);
            if (entry.ColdWar) GameLinkText = description;
        }
    }
}

sealed class FeaturedDot : Control {
    readonly Color Accent;
    public bool SelectedSlide;

    public FeaturedDot(Color accent) {
        Accent = accent;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.StandardClick | ControlStyles.Selectable,true);
        Size = new Size(17,24);
        Margin = Padding.Empty;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        Cursor = Cursors.Hand;
    }

    internal void PerformClick() { OnClick(EventArgs.Empty); }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) return;
        e.SuppressKeyPress = true;
        PerformClick();
    }

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (SelectedSlide) {
            using (var fill = new SolidBrush(Accent))
            using (var shape = Surface.Outline(new Rectangle(1,8,15,7),4)) e.Graphics.FillPath(fill,shape);
        } else {
            using (var fill = new SolidBrush(Color.FromArgb(135,137,136))) e.Graphics.FillEllipse(fill,5,8,7,7);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,5,16,14));
    }
}

sealed class InstallBackdrop : Form {
    public InstallBackdrop(Rectangle bounds) {
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        Bounds = bounds;
        Opacity = .60;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
}

sealed class InstallComponentChoice : CheckBox {
    readonly Color Accent, Ink;
    readonly string RequiredLabel;
    public bool FitTitle;

    public InstallComponentChoice(Color accent,Color ink,string requiredLabel) {
        Accent = accent;
        Ink = ink;
        RequiredLabel = requiredLabel;
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque,true);
        SetStyle(ControlStyles.OptimizedDoubleBuffer,false);
    }

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var square = new Rectangle(4,11,17,17);
        using (var mark = Surface.Outline(square,4))
        using (var fill = new SolidBrush(Enabled ? Accent : Surface.Blend(BackColor,Accent,.52f)))
        using (var edge = new Pen(Surface.Blend(BackColor,Ink,.32f))) {
            if (Checked) e.Graphics.FillPath(fill,mark);
            else e.Graphics.DrawPath(edge,mark);
        }
        if (Checked) {
            using (var check = new Pen(Color.FromArgb(25,25,23),1.6f))
                e.Graphics.DrawLines(check,new[] { new Point(8,19),new Point(12,23),new Point(17,15) });
        }
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
        int maximumWidth = FitTitle ? Math.Max(30,Width - 49 -
            (RequiredLabel == null ? 0 : TextRenderer.MeasureText(RequiredLabel,Font).Width + 9)) : 218;
        Font titleFont = Font;
        Font compact = null;
        if (FitTitle) {
            float size = Font.Size;
            while (TextRenderer.MeasureText(e.Graphics,Text,titleFont,new Size(maximumWidth,Int32.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height > Height - 2 && size > 8) {
                size = Math.Max(8,size - .5f);
                if (compact != null) compact.Dispose();
                compact = new Font(Font.FontFamily,size,Font.Style);
                titleFont = compact;
            }
        }
        int measuredWidth = TextRenderer.MeasureText(Text,titleFont).Width;
        int titleWidth = Math.Min(maximumWidth,measuredWidth);
        if (FitTitle && measuredWidth > maximumWidth) {
            var textFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            int height = Math.Min(Height,TextRenderer.MeasureText(e.Graphics,Text,titleFont,
                new Size(maximumWidth,Int32.MaxValue),textFlags).Height);
            TextRenderer.DrawText(e.Graphics,Text,titleFont,new Rectangle(32,(Height-height)/2,maximumWidth,height),Ink,textFlags);
        } else {
            TextRenderer.DrawText(e.Graphics,Text,titleFont,new Rectangle(32,0,titleWidth+2,Height),Ink,flags | TextFormatFlags.EndEllipsis);
        }
        if (compact != null) compact.Dispose();
        if (RequiredLabel != null) {
            int width = TextRenderer.MeasureText(RequiredLabel,Font).Width;
            var badge = new Rectangle(39+titleWidth,11,width+9,17);
            using (var shape = Surface.Outline(badge,4))
            using (var fill = new SolidBrush(Color.FromArgb(78,35,36)))
            using (var edge = new Pen(Color.FromArgb(132,64,66))) {
                e.Graphics.FillPath(fill,shape);
                e.Graphics.DrawPath(edge,shape);
            }
            TextRenderer.DrawText(e.Graphics,RequiredLabel,Font,badge,Color.FromArgb(249,184,184),flags | TextFormatFlags.HorizontalCenter);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,3,Width-2,Height-6));
    }
}
