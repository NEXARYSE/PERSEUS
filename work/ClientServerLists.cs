using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
partial class Launcher {
    const string WarsawServersQuery="{ servers(limit:100) { id server { activePlayers country { country { isoCode } } state { name level { map gameMode } slots {playersCap} } } } }";
    static Dictionary<string,object> ServerObject(object data) {var result=data as Dictionary<string,object>;if(result==null)throw new FormatException("Server response missing.");return result;}
    static object ServerValue(Dictionary<string,object> data,string key) {object value;if(!data.TryGetValue(key,out value))throw new FormatException("Server field missing: "+key);return value;}
    static Dictionary<string,object> ServerJson(string json) {var parser=new JavaScriptSerializer {MaxJsonLength=8388608};object value=parser.DeserializeObject(json);if(value is string)value=parser.DeserializeObject((string)value);return ServerObject(value);}
    async Task<List<ListedServer>> FetchClientServerList(CatalogGame game) {
        if(game.Id=="halo2")return await FetchCartographerServers();
        if(game.Id=="bfbc2" || game.Id=="bf3")return await FetchBflistServers(game.Id);
        if(game.Id=="tf2")return await FetchNorthstarServers();
        if(game.Id=="mw2019")return await FetchModernWarfareServers();
        if(game.Id=="swbf2")return (await KyberServerCounts.FetchList()).Select(entry=>new ListedServer {Address=entry.Id,Name=entry.Name,Map=entry.Map,Mode=entry.Mode,Region=entry.Region,Players=entry.Players,Capacity=entry.Capacity,Ping=-1,GameType="KYBER"}).ToList();
        if(game.Id=="bf1" || game.Id=="bfv") {
            var result=new List<ListedServer>();int pages=1;
            for(int page=1;page<=pages;page++) {
                var root=ServerJson(await PlayerCountsClient.GetStringAsync("https://api.marne.io/v2/games/"+game.Id+"/servers?page="+page));
                var items=ServerValue(root,"data") as object[];if(items==null)throw new FormatException();
                foreach(var value in items) {var item=ServerObject(value);if(ServerText(item,"game")!=game.Id)throw new FormatException();
                    result.Add(new ListedServer {Address=Convert.ToString(ServerValue(item,"id")),Name=ServerText(item,"name"),Map=ServerText(item,"mapName"),Mode=ServerText(item,"gameMode"),Region=ServerText(item,"region"),Players=ServerNumber(item,"currentPlayers"),Capacity=ServerNumber(item,"maxPlayers"),Bots=ServerNumber(item,"botCount"),Ping=-1,GameType=game.Id=="bf1"?"MARNE":"TONGA"});}
                object pagination;if(root.TryGetValue("pagination",out pagination)){pages=ServerNumber(ServerObject(pagination),"totalPages");if(pages<0||pages>100)throw new FormatException();}
            }return result.GroupBy(server=>server.Address).Select(group=>group.First()).ToList();
        }
        if(game.Id=="bf4") {
            using(var content=new StringContent(new JavaScriptSerializer().Serialize(new {query=WarsawServersQuery}),Encoding.UTF8,"application/json"))
            using(var response=await WarsawCountClient.PostAsync(WarsawCountSource,content)) {
                response.EnsureSuccessStatusCode();var root=ServerJson(await response.Content.ReadAsStringAsync());
                var data=ServerObject(ServerValue(root,"data"));var values=ServerValue(data,"servers") as object[];if(values==null)throw new FormatException();
                var result=new List<ListedServer>();foreach(var value in values){var item=ServerObject(value);object live;if(!item.TryGetValue("server",out live)||live==null)continue;
                    var server=ServerObject(live);var state=ServerObject(ServerValue(server,"state"));var level=ServerObject(ServerValue(state,"level"));var slots=ServerObject(ServerValue(state,"slots"));
                    var country=ServerObject(ServerValue(ServerObject(ServerValue(server,"country")),"country"));
                    result.Add(new ListedServer {Address=Convert.ToString(ServerValue(item,"id")),Name=ServerText(state,"name"),Map=ServerText(level,"map"),Mode=ServerText(level,"gameMode"),Region=ServerText(country,"isoCode"),Players=ServerNumber(server,"activePlayers"),Capacity=ServerNumber(slots,"playersCap"),Ping=-1,GameType="WARSAW"});
                }return result;
            }
        }
        if(game.BattleCat) {
            var result=new List<ListedServer>();
            foreach(var source in new[] {new[] {BattleCatStatusUrl,OfficialStatusPin,"BattleCat Official"},new[] {MalsStatusUrl,MalsStatusPin,"Mals NA Central Server"}}) {
                try {
                    string json=await ReadPinnedStatus(source[0],source[1]);if(!IsBattleCatServerStatus(json))continue;
                    long? players=null;try {players=ReadBattleCatPlayers(json);}catch(FormatException){}
                    result.Add(new ListedServer {Address=source[0],Name=source[2],Map="",Mode="",Region=source[0]==MalsStatusUrl?"NA":"",Players=players.HasValue?(int)players.Value:0,PlayersUnknown=!players.HasValue,Capacity=0,Ping=-1,GameType="BATTLECAT"});
                }catch(System.Net.WebException){}catch(System.IO.IOException){}
            }return result;
        }
        throw new InvalidOperationException("The VU public server list is not available. Browse its servers in Venice Unleashed.");
    }
}
