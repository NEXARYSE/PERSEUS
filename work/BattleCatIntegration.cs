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
        Func<string[]> components;
        return CreateInstallOptions(game,out destination,out components);
    }
    void ShowBattleCatInstall(CatalogGame game) {
        if (CatalogDownload != null) { Error("Wait for the current installation to finish.",null); return; }
        Func<string> destination;
        using (var dialog = CreateBattleCatInstall(game,out destination))
        using (var shade = new InstallBackdrop(Bounds)) {
            shade.Show(this);
            if (dialog.ShowDialog(shade) != DialogResult.OK) return;
            string folder = destination();
            if (BattleCatInstaller.Ready(folder)) {
                try { BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName); }
                catch (Exception ex) { Error("Could not configure BattleCat.",ex); return; }
                StoreGamePlacement(game,folder,0); ShowPage();
            } else StartCatalogDownload(game,folder,new string[0],true);
        }
    }
}
