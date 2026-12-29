using System;
using System.IO;
using System.Windows.Forms;

partial class Launcher {
    bool ShowAdditionalModResources(CatalogGame game) {
        string title,description,url,folder=null;
        switch(game.Id) {
            case "tf2": title="Northstar mods";description="Browse Northstar mods on Thunderstore. Install compatible mods using a Northstar mod manager or the official manual instructions; required server mods are handled by Northstar where supported.";url="https://thunderstore.io/c/northstar/";folder=Path.Combine(CatalogFolder(game),"R2Northstar","mods");break;
            case "halo2": title="Cartographer custom maps";description="Browse the Halo 2 community map repository. Cartographer supports downloading required maps in game. Custom maps use the native Halo 2 Maps folder.";url="https://www.h2maps.net/";folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"My Games","Halo 2","Maps");break;
            case "bfbc2": title="Bad Company 2 mods and tools";description="Browse Project Rome's mod releases and BFBC2 Toolkit resources. Follow each author's game-version and server requirements. File-based mods require manual setup.";url="https://community.veniceunleashed.net/c/project-rome/11";folder=CatalogFolder(game);break;
            case "cw": title="Cold War T9 Mod Manager";description="Browse supported Zombies mods through T9 Mod Manager. Check your game and T9 client version against the tool's compatibility instructions.";url="https://github.com/FanaticSoftware/T9ModManager";break;
            case "ww2": title="S2x modding resources";description="Browse S2x modding resources and follow your client version's documentation and each mod author's installation instructions.";url="https://alterware.dev/";folder=CatalogFolder(game);break;
            case "bo4": title="Project BO4 mods";description="Browse Shield-compatible mods and the Enhancement Mod's installation instructions. Check your Project BO4 build before installing; supported mods can also be managed by the native Shield client.";url="https://github.com/NotNierPea/T8-EnhancementMod";folder=Path.Combine(CatalogFolder(game),"project-bo4");break;
            case "hmw": title="HorizonMW modding resources";description="Find HorizonMW client documentation and community development resources. Follow the instructions for your client build when adding scripts or other custom content.";url="https://github.com/HorizonMW/HorizonMW-Client";folder=CatalogFolder(game);break;
            default:return false;
        }
        var box=Box(title,description);box.Tag="Client mods";
        var browse=Action("Browse mods / resources",delegate{OpenTarget(url);},true);browse.Enabled=!Offline;box.Controls.Add(browse);
        var instructions=Action("Client setup / instructions",delegate {
            if(game.Id=="tf2")OpenTarget("https://docs.northstar.tf/Wiki/installing-northstar/manual-installation/");
            else if(game.Id=="halo2")OpenTarget("https://www.halo2pc.com/install/");
            else if(game.Id=="bfbc2")OpenTarget("https://community.veniceunleashed.net/t/tool-bfbc2-toolkit/297");
            else OpenTarget(url);
        });instructions.Enabled=!Offline;box.Controls.Add(instructions);
        if(folder!=null) {
            var open=Action(game.Id=="halo2"?"Open custom maps folder":game.Id=="tf2"?"Open mods folder":"Open game folder",delegate{OpenTarget(folder);});open.Enabled=Directory.Exists(folder);box.Controls.Add(open);
        }
        Pages.Controls.Add(box);Pages.Controls.Add(Copy("These resources are available before setup. Downloads and compatibility are managed by the named project; PERSEUS does not auto-install these mods.",9,Muted));return true;
    }
}
