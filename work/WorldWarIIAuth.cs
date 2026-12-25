using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// This implements the upstream public OAuth/membership/pass contract, not a local pass generator.
sealed class WorldWarIIAuth {
    internal const string Guild = "1563364055543185470";
    internal const string Scopes = "identify guilds.members.read";
    internal sealed class Credentials {
        public string Access, Refresh, Client, User;
    }
    internal sealed class JoinInfo {
        public int Matches;
        public bool Quad;
    }
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PERSEUS.Discord.OAuth.v1");
    static Dictionary<string,object> Parse(string json) {
        try {
            var result = new JavaScriptSerializer { MaxJsonLength = 65536 }.Deserialize<Dictionary<string,object>>(json);
            if (result != null) return result;
        } catch (ArgumentException) {} catch (InvalidOperationException) {}
        throw new InvalidDataException("The authorization service returned invalid data.");
    }
    static string Text(Dictionary<string,object> data,string key) {
        object value;
        return data.TryGetValue(key,out value) ? value as string : null;
    }
    internal static Credentials Tokens(string json,string client,string user,string previousRefresh) {
        var data = Parse(json);
        string access = Text(data,"access_token"), refresh = Text(data,"refresh_token"), scope = Text(data,"scope");
        if (String.IsNullOrWhiteSpace(access) || !String.Equals(Text(data,"token_type"),"Bearer",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Discord returned an invalid access token.");
        if (scope != null && Array.IndexOf(scope.Split(' '),"guilds.members.read") < 0)
            throw new InvalidOperationException("Discord consent did not include server membership. Link Discord again.");
        return new Credentials { Access = access, Refresh = refresh ?? previousRefresh, Client = client, User = user };
    }
    internal static void Save(string path,Credentials value) {
        byte[] plain = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value));
        try {
            byte[] encrypted = ProtectedData.Protect(plain,Entropy,DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N");
            try {
                File.WriteAllBytes(temporary,encrypted);
                if (File.Exists(path)) File.Replace(temporary,path,null);
                else File.Move(temporary,path);
            } finally { if (File.Exists(temporary)) File.Delete(temporary); }
        } finally { Array.Clear(plain,0,plain.Length); }
    }
    internal static Credentials Load(string path,string user,string client) {
        if (!File.Exists(path)) return null;
        byte[] plain = null;
        try {
            plain = ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy,DataProtectionScope.CurrentUser);
            var value = new JavaScriptSerializer().Deserialize<Credentials>(Encoding.UTF8.GetString(plain));
            return value != null && value.User == user && value.Client == client &&
                !String.IsNullOrWhiteSpace(value.Access) ? value : null;
        } catch (CryptographicException) { return null; }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        finally { if (plain != null) Array.Clear(plain,0,plain.Length); }
    }
    internal static Uri Gate(string address) {
        Uri result;
        if (!Uri.TryCreate(address,UriKind.Absolute,out result) || result.Scheme != "https" ||
            result.UserInfo.Length != 0 || result.AbsolutePath != "/" || result.Query.Length != 0 || result.Fragment.Length != 0)
            throw new InvalidOperationException("WWII authorization needs an HTTPS gate origin supplied by the server owner. Discord tokens cannot be sent to the published HTTP address.");
        return result;
    }
    static void CheckStatus(HttpResponseMessage response) {
        if (response.StatusCode == (HttpStatusCode)429) {
            string retry = response.Headers.RetryAfter == null ? "the server retry interval" : response.Headers.RetryAfter.ToString();
            throw new InvalidOperationException("Authorization is rate limited. Wait " + retry + " before trying again.");
        }
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new InvalidOperationException("Renew your Discord link in Settings, then try WWII again.");
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("WWII authorization was refused (HTTP " + (int)response.StatusCode + "). No game was launched.");
    }
    internal static void CheckMember(HttpStatusCode status,string body,string expectedUser,DateTimeOffset now) {
        if (status == HttpStatusCode.NotFound)
            throw new InvalidOperationException("Join the Nexaverse Discord at https://discord.gg/Uyf7dde4s, then try again.");
        using (var response = new HttpResponseMessage(status)) CheckStatus(response);
        var member = Parse(body);
        object user, pending, until;
        if (!member.TryGetValue("user",out user) || !(user is Dictionary<string,object>) ||
            Text((Dictionary<string,object>)user,"id") != expectedUser || String.IsNullOrEmpty(expectedUser))
            throw new InvalidDataException("Discord membership does not match the linked account. Link Discord again.");
        if (member.TryGetValue("pending",out pending) && (!(pending is bool) || (bool)pending))
            throw new InvalidOperationException("Finish the Nexaverse Discord membership screening, then try again.");
        if (member.TryGetValue("communication_disabled_until",out until) && until != null) {
            DateTimeOffset expires;
            if (!(until is string) || !DateTimeOffset.TryParse((string)until,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out expires))
                throw new InvalidDataException("Discord returned an invalid timeout value.");
            if (expires > now) throw new InvalidOperationException("Your Nexaverse Discord account is currently timed out.");
        }
    }
    internal static JoinInfo ReadPass(string json) {
        var data = Parse(json);
        string pass = Text(data,"pass");
        if (pass == null || !Regex.IsMatch(pass,@"\A[0-9a-f]{10}\z"))
            throw new InvalidDataException("The WWII gate returned an invalid join pass.");
        object matches, quad;
        var result = new JoinInfo();
        if (data.TryGetValue("matches",out matches)) {
            if (!(matches is int) || (int)matches < 0) throw new InvalidDataException("Invalid verified match count.");
            result.Matches = (int)matches;
        }
        if (data.TryGetValue("quad",out quad)) {
            if (!(quad is bool)) throw new InvalidDataException("Invalid verified XP eligibility.");
            result.Quad = (bool)quad;
        }
        return result;
    }
    internal static async Task<JoinInfo> Authorize(HttpClient http,Uri gate,Credentials credentials,string name,
        Action<Credentials> persist,CancellationToken cancel) {
        gate = Gate(gate.AbsoluteUri);
        if (credentials == null || String.IsNullOrWhiteSpace(credentials.Access) || String.IsNullOrWhiteSpace(credentials.User))
            throw new InvalidOperationException("Link Discord in Settings before authorizing WWII.");
        if (String.IsNullOrWhiteSpace(name) || Encoding.UTF8.GetByteCount(name) > 35 || name.IndexOfAny(new[] {'\r','\n','\0'}) >= 0)
            throw new InvalidOperationException("Set a WWII player name of 1–35 UTF-8 bytes in Settings before playing.");
        for (int attempt = 0; attempt < 2; attempt++) {
            using (var request = new HttpRequestMessage(HttpMethod.Get,"https://discord.com/api/v10/users/@me/guilds/" + Guild + "/member")) {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",credentials.Access);
                using (var response = await http.SendAsync(request,cancel)) {
                    if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0 && !String.IsNullOrWhiteSpace(credentials.Refresh)) {
                        using (var form = new FormUrlEncodedContent(new Dictionary<string,string> {
                            {"grant_type","refresh_token"},{"client_id",credentials.Client},{"refresh_token",credentials.Refresh}
                        }))
                        using (var refresh = await http.PostAsync("https://discord.com/api/v10/oauth2/token",form,cancel)) {
                            CheckStatus(refresh);
                            credentials = Tokens(await refresh.Content.ReadAsStringAsync(),credentials.Client,credentials.User,credentials.Refresh);
                            persist(credentials);
                        }
                        continue;
                    }
                    CheckStatusExceptMissing(response);
                    CheckMember(response.StatusCode,await response.Content.ReadAsStringAsync(),credentials.User,DateTimeOffset.UtcNow);
                }
            }
            // The upstream gate records the pass against the name and public IP. It is not a game command.
            using (var content = new StringContent(new JavaScriptSerializer().Serialize(new Dictionary<string,string> {
                {"name",name},{"token",credentials.Access}
            }),Encoding.UTF8,"application/json"))
            using (var response = await http.PostAsync(new Uri(gate,"v1/pass"),content,cancel)) {
                CheckStatus(response);
                return ReadPass(await response.Content.ReadAsStringAsync());
            }
        }
        throw new InvalidOperationException("Renew your Discord link in Settings.");
    }
    static void CheckStatusExceptMissing(HttpResponseMessage response) {
        if (response.StatusCode != HttpStatusCode.NotFound) CheckStatus(response);
    }
}
