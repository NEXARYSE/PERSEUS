using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Launcher {
    const string BattleCatDiscordInvite = "https://discord.gg/R629rYhCg5";
    Button BattleCatDiscordButton() {
        var join=Action("Join BattleCat Discord",delegate {OpenTarget(BattleCatDiscordInvite);},true);
        join.Name="JoinBattleCatDiscord";
        join.AccessibleName="Join BattleCat Discord";
        join.Enabled=!Offline;
        return join;
    }
    Form CreateBattleCatAccessDialog() {
        var dialog=CatalogDialog("BattleCat online access",540,294);
        var text=Copy("To play on BattleCat Official, join the BattleCat Discord server, then sign in through BattleCat with the same Discord account.",10,Ink);
        text.Name="BattleCatMembershipNotice"; text.AutoSize=false; text.SetBounds(24,78,492,70);
        var note=Copy("BattleCat verifies membership when you connect.",9,Muted);
        note.Location=new Point(24,154);
        var join=BattleCatDiscordButton(); join.AutoSize=false; join.SetBounds(24,183,225,38);
        dialog.Controls.AddRange(new Control[]{text,note,join});
        var next=CatalogDialogButtons(dialog,"Open BattleCat");
        next.Width=145; next.Left=dialog.ClientSize.Width-169;
        ((Button)dialog.CancelButton).Left=next.Left-109;
        return dialog;
    }
    bool ConfirmBattleCatAccess() {
        if(Data.BattleCatDiscordNoticeSeen) return true;
        using(var dialog=CreateBattleCatAccessDialog()) {
            if(dialog.ShowDialog(this)!=DialogResult.OK) return false;
        }
        Data.BattleCatDiscordNoticeSeen=true; Save();
        return true;
    }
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
        using (var choice = CatalogDialog("Setup " + game.Title,520,352)) {
            var options = new List<RadioButton>();
            var existing = CatalogChoice(choice,"I already have the game installed","Link your Season 3 folder. Only missing BattleCat client files are installed.",66,true,options);
            options.Add(existing);
            var download = CatalogChoice(choice,"Download the game","Download the base game and install BattleCat through PERSEUS.",142,!Offline,options);
            options.Add(download);
            var membership=Copy("BattleCat Official requires BattleCat Discord membership.",9,Muted);
            membership.Location=new Point(24,220);
            var join=BattleCatDiscordButton(); join.AutoSize=false; join.SetBounds(24,244,225,36);
            choice.Controls.AddRange(new Control[]{membership,join});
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
