using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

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
        ChooseSetup:
        bool existingSelected;
        using (var choice = CatalogDialog("Setup " + game.Title,520,292)) {
            var options = new List<RadioButton>();
            var existing = CatalogChoice(choice,"I already have the game installed","Link your Season 3 folder. Only missing BattleCat client files are installed.",66,true,options);
            options.Add(existing);
            var download = CatalogChoice(choice,"Download the game","Download the base game and install BattleCat through PERSEUS.",142,!Offline,options);
            options.Add(download);
            existing.Checked = true;
            CatalogDialogButtons(choice,"Continue");
            if (choice.ShowDialog(this) != DialogResult.OK) return;
            existingSelected = existing.Checked;
        }
        if (existingSelected) {
            string folder = SelectWindowsInstallFolder(this,T("Select the folder where the game is installed."),CatalogFolder(game));
            if (folder == null) return;
            try {
                BattleCatInstaller.ValidateGame(folder);
                if (BattleCatInstaller.Ready(folder)) {
                    BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName);
                    StoreGamePlacement(game,folder,0); ShowPage();
                } else if (Offline) Error("Connect to the internet to install the BattleCat client.",null);
                else StartCatalogDownload(game,folder,new string[0],true);
            } catch (Exception ex) { Error("Could not link XDefiant.",ex); }
            return;
        }
        Func<string> destination;
        using (var dialog = CreateBattleCatInstall(game,out destination))
        using (var shade = new InstallBackdrop(Bounds)) {
            shade.Show(this);
            var result = dialog.ShowDialog(shade);
            if (result == DialogResult.Retry) goto ChooseSetup;
            if (result != DialogResult.OK) return;
            string folder = destination();
            if (BattleCatInstaller.Ready(folder)) {
                try { BattleCatInstaller.ConfigureServer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BattleCat"),Data.PlayerName); }
                catch (Exception ex) { Error("Could not configure BattleCat.",ex); return; }
                StoreGamePlacement(game,folder,0); ShowPage();
            } else StartCatalogDownload(game,folder,new string[0],true);
        }
    }
}
