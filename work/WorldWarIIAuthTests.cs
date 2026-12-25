using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class WorldWarIIAuthTests {
    const string User = "123456789012345678";
    const string Member = "{\"user\":{\"id\":\"123456789012345678\"},\"pending\":false,\"communication_disabled_until\":null}";
    const string Pass = "{\"pass\":\"012345abcd\",\"matches\":52,\"quad\":true}";
    static int checks;
    static void Check(bool value,string name) { if (!value) throw new Exception(name); checks++; }
    static void Reject(Action action,string name) {
        try { action(); } catch (InvalidOperationException) { checks++; return; }
        catch (InvalidDataException) { checks++; return; }
        throw new Exception("Accepted " + name);
    }
    sealed class Handler : HttpMessageHandler {
        internal readonly Queue<Func<HttpRequestMessage,HttpResponseMessage>> Steps = new Queue<Func<HttpRequestMessage,HttpResponseMessage>>();
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
            token.ThrowIfCancellationRequested();
            Calls++;
            if (Steps.Count == 0) throw new Exception("Unexpected network request: " + request.RequestUri);
            return Task.FromResult(Steps.Dequeue()(request));
        }
    }
    static HttpResponseMessage Reply(HttpStatusCode code,string body) {
        return new HttpResponseMessage(code) { Content = new StringContent(body,Encoding.UTF8,"application/json") };
    }
    static WorldWarIIAuth.Credentials Credentials() {
        return new WorldWarIIAuth.Credentials { Access = "fixture-access",Refresh = "fixture-refresh",User = User,Client = "fixture-client" };
    }
    static async Task Run(string folder) {
        foreach (var address in new[] {"http://gate.example/","https://user@gate.example/","https://gate.example/path","https://gate.example/?q=1","https://gate.example/#fragment"})
            Reject(delegate { WorldWarIIAuth.Gate(address); },address);
        var gate = WorldWarIIAuth.Gate("https://gate.example/");
        Check(gate.Host == "gate.example","valid secure gate");
        var now = DateTimeOffset.UtcNow;
        WorldWarIIAuth.CheckMember(HttpStatusCode.OK,Member,User,now);
        foreach (var body in new[] {"null","{}","not JSON",Member.Replace(User,"000000000000000000"),Member.Replace("false","true"),
            Member.Replace("null","\"2099-01-01T00:00:00Z\""),Member.Replace("null","\"invalid\"")})
            Reject(delegate { WorldWarIIAuth.CheckMember(HttpStatusCode.OK,body,User,now); },"invalid/restricted membership");
        Reject(delegate { WorldWarIIAuth.CheckMember(HttpStatusCode.NotFound,"{}",User,now); },"non-member");
        foreach (var body in new[] {"{}","null","bad JSON",Pass.Replace("012345abcd","wrong"),Pass.Replace("52","-1"),Pass.Replace("true","\"yes\"")})
            Reject(delegate { WorldWarIIAuth.ReadPass(body); },"invalid pass");
        Check(WorldWarIIAuth.ReadPass(Pass).Quad && WorldWarIIAuth.ReadPass(Pass).Matches == 52,"verified pass eligibility");
        Reject(delegate { WorldWarIIAuth.Tokens("{\"access_token\":\"fixture\",\"token_type\":\"Bearer\",\"scope\":\"identify\"}","c",User,null); },"insufficient OAuth scopes");
        string path = Path.Combine(folder,"credentials.dpapi");
        WorldWarIIAuth.Save(path,Credentials());
        Check(Encoding.UTF8.GetString(File.ReadAllBytes(path)).IndexOf("fixture-access",StringComparison.Ordinal) < 0,"encrypted at rest");
        Check(WorldWarIIAuth.Load(path,User,"fixture-client").Refresh == "fixture-refresh","DPAPI round trip");
        Check(WorldWarIIAuth.Load(path,"another-user","fixture-client") == null,"account binding");
        Check(WorldWarIIAuth.Load(path,User,"another-client") == null,"client binding");
        var updated = Credentials(); updated.Access = "replacement";
        WorldWarIIAuth.Save(path,updated);
        Check(WorldWarIIAuth.Load(path,User,"fixture-client").Access == "replacement","atomic replacement");
        File.WriteAllText(path,"corrupt");
        Check(WorldWarIIAuth.Load(path,User,"fixture-client") == null,"corrupt credential rejection");

        var handler = new Handler();
        handler.Steps.Enqueue(delegate(HttpRequestMessage request) {
            Check(request.RequestUri.Host == "discord.com" && request.RequestUri.AbsolutePath.EndsWith("/" + WorldWarIIAuth.Guild + "/member"),"guild endpoint");
            Check(request.Headers.Authorization.Parameter == "fixture-access","Discord bearer header");
            return Reply(HttpStatusCode.OK,Member);
        });
        handler.Steps.Enqueue(delegate(HttpRequestMessage request) {
            Check(request.RequestUri.AbsoluteUri == "https://gate.example/v1/pass","join endpoint");
            Check(request.Headers.Authorization == null,"no ambient Discord bearer on gate");
            var payload = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(request.Content.ReadAsStringAsync().Result);
            Check(payload["name"] == "NEXARYSE" && payload["token"] == "fixture-access","upstream name/token payload");
            return Reply(HttpStatusCode.OK,Pass);
        });
        using (var http = new HttpClient(handler)) {
            var result = await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate {},CancellationToken.None);
            Check(result.Matches == 52 && result.Quad && handler.Calls == 2,"authorized lifecycle");
        }
        handler = new Handler();
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.Unauthorized,"{}"); });
        handler.Steps.Enqueue(delegate(HttpRequestMessage request) {
            Check(request.RequestUri.AbsoluteUri == "https://discord.com/api/v10/oauth2/token","refresh endpoint");
            Check(request.Content.ReadAsStringAsync().Result.Contains("refresh_token=fixture-refresh"),"refresh form");
            return Reply(HttpStatusCode.OK,"{\"access_token\":\"renewed\",\"refresh_token\":\"rotated\",\"token_type\":\"Bearer\",\"scope\":\"identify guilds.members.read\"}");
        });
        handler.Steps.Enqueue(delegate(HttpRequestMessage request) {
            Check(request.Headers.Authorization.Parameter == "renewed","renewed membership request");
            return Reply(HttpStatusCode.OK,Member);
        });
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.OK,Pass); });
        bool persisted = false;
        using (var http = new HttpClient(handler)) {
            await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate(WorldWarIIAuth.Credentials value) {
                persisted = value.Access == "renewed" && value.Refresh == "rotated" && value.User == User;
            },CancellationToken.None);
        }
        Check(persisted && handler.Calls == 4,"refresh rotation saved and revalidated");
        handler = new Handler();
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.Unauthorized,"{}"); });
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.OK,"{\"access_token\":\"still-invalid\",\"token_type\":\"Bearer\"}"); });
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.Unauthorized,"{}"); });
        using (var http = new HttpClient(handler)) {
            try {
                await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate {},CancellationToken.None);
                throw new Exception("Repeated expired token accepted");
            } catch (InvalidOperationException) { Check(handler.Calls == 3,"refresh bounded to one attempt"); }
        }
        handler = new Handler();
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.OK,Member); });
        handler.Steps.Enqueue(delegate { return Reply(HttpStatusCode.OK,"{\"pass\":\"invalid\"}"); });
        using (var http = new HttpClient(handler)) {
            try {
                await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate {},CancellationToken.None);
                throw new Exception("Invalid issued pass accepted");
            } catch (InvalidDataException) { Check(handler.Calls == 2,"invalid gate result blocks authorization"); }
        }
        foreach (var code in new[] {HttpStatusCode.NotFound,HttpStatusCode.Forbidden,(HttpStatusCode)429,HttpStatusCode.Redirect,HttpStatusCode.InternalServerError}) {
            handler = new Handler();
            handler.Steps.Enqueue(delegate {
                var response = Reply(code,"{}");
                if ((int)code == 429) response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
                return response;
            });
            using (var http = new HttpClient(handler)) {
                try {
                    await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate {},CancellationToken.None);
                    throw new Exception("Authorization accepted " + code);
                } catch (InvalidOperationException) { Check(handler.Calls == 1,"no gate after rejection " + code); }
            }
        }
        handler = new Handler();
        using (var http = new HttpClient(handler)) {
            try {
                await WorldWarIIAuth.Authorize(http,gate,Credentials(),new string('x',36),delegate {},CancellationToken.None);
                throw new Exception("Long name accepted");
            } catch (InvalidOperationException) { Check(handler.Calls == 0,"no network for invalid name"); }
            using (var canceled = new CancellationTokenSource()) {
                canceled.Cancel();
                try {
                    await WorldWarIIAuth.Authorize(http,gate,Credentials(),"NEXARYSE",delegate {},canceled.Token);
                    throw new Exception("Canceled authorization accepted");
                } catch (OperationCanceledException) { Check(handler.Calls == 0,"canceled authorization sends no request"); }
            }
        }
        Console.WriteLine("PASS: " + checks + " WWII authorization checks; fixture HTTP only, no real credentials or live server acceptance.");
    }
    static int Main(string[] args) {
        try { Run(args[0]).GetAwaiter().GetResult(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
