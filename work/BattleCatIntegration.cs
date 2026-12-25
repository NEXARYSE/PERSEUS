using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Launcher {
    static System.Diagnostics.ProcessStartInfo BattleCatStartInfo(string folder) {
        if (!BattleCatInstaller.Ready(folder)) throw new IOException("Install BattleCat into XDefiant Season 3 before playing.");
        return new System.Diagnostics.ProcessStartInfo(Path.Combine(folder,"BattleCatLauncher.exe")) { WorkingDirectory = folder,UseShellExecute = true };
    }
    Form CreateBattleCatInstall(CatalogGame game,out Func<string> destination) {
        var dialog = CatalogDialog("Install XDefiant",560,420);
        var text = Copy("Select your existing XDefiant Season 3 (main_1963) folder. PERSEUS installs BattleCat beside XDefiant.exe, backs up replaced client files and adds the official server. Base-game files are not downloaded.",10,Muted);
        text.AutoSize = false; text.SetBounds(24,65,510,78);
        var label = InstallCaption("Installation location",24,149);
        var path = new TextBox { Name = "BattleCatInstallPath",ReadOnly = true,BackColor = TileColor,ForeColor = Ink };
        path.SetBounds(24,176,390,32);
        var status = Copy("BattleCat client: 10.4 MiB download. Discord sign-in opens in BattleCat.",9,Muted);
        status.AutoSize = false; status.SetBounds(24,218,510,39);
        var information = Copy("Official server: 45.94.31.65. BattleCat handles its updates and waiting queue. P2P stays off for new configurations; enable it in BattleCat only if you want to share your IP with match peers.",10,Muted);
        information.AutoSize = false; information.SetBounds(24,270,510,82);
        var install = CatalogDialogButtons(dialog,"Install"); install.Enabled = false;
        var browse = Action("Browse",delegate {
            using (var picker = new FolderBrowserDialog { Description = "Select XDefiant Season 3 (main_1963)",ShowNewFolderButton = false }) {
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                try { BattleCatInstaller.ValidateGame(picker.SelectedPath); path.Text = picker.SelectedPath; }
                catch (Exception ex) { status.Text = ex.Message; }
            }
        }); browse.AutoSize = false; browse.SetBounds(426,172,108,38);
        path.TextChanged += delegate {
            install.Text = BattleCatInstaller.Ready(path.Text) ? "Link installation" : "Install";
            install.Enabled = !String.IsNullOrWhiteSpace(path.Text) && (BattleCatInstaller.Ready(path.Text) || !Offline);
        };
        dialog.Controls.AddRange(new Control[] {text,label,path,browse,status,information});
        destination = () => path.Text;
        return dialog;
    }
    void ShowBattleCatInstall(CatalogGame game) {
        if (CatalogDownload != null) { Error("Wait for the current installation to finish.",null); return; }
        Func<string> destination;
        using (var dialog = CreateBattleCatInstall(game,out destination)) {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string folder = destination();
            if (BattleCatInstaller.Ready(folder)) {
                try { BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName); }
                catch (Exception ex) { Error("Could not configure BattleCat.",ex); return; }
                StoreGamePlacement(game,folder,0); ShowPage();
            } else StartCatalogDownload(game,folder,new string[0],true);
        }
    }
}
