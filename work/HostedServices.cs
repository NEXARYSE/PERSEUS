using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Launcher {
    const string ReleaseRepository = "NEXARYSE/PERSEUS";
    static readonly Uri HostedOrigin = ReadHostedOrigin();
    static readonly HttpClient HostedClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
        Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 128 * 1024
    };
    static bool HostedSelfTest;
    static bool HostedFeaturesEnabled { get { return HostedOrigin != null && !HostedSelfTest; } }
    string hostedCredential;

    static Uri ReadHostedOrigin() {
        using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("HostedOrigin.txt")) {
            if (stream == null) return null;
            using (var reader = new StreamReader(stream)) {
                Uri origin;
                if (Uri.TryCreate(reader.ReadToEnd().Trim(),UriKind.Absolute,out origin) &&
                    origin.Scheme == Uri.UriSchemeHttps && origin.UserInfo.Length == 0 &&
                    origin.AbsolutePath == "/" && origin.Query.Length == 0 && origin.Fragment.Length == 0) return origin;
                return null;
            }
        }
    }

    sealed class HostedFriend {
        public string handle { get; set; }
        public string state { get; set; }
        public bool online { get; set; }
    }
    sealed class HostedReply {
        public string error { get; set; }
        public string handle { get; set; }
        public long online { get; set; }
        public HostedFriend[] friends { get; set; }
        public HttpStatusCode Status;
    }

    string HostedCredential(bool create) {
        if (hostedCredential != null) return hostedCredential;
        string path = Path.Combine(Folder,"hosted-account.dat");
        byte[] bytes;
        if (File.Exists(path)) {
            bytes = ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
        } else {
            if (!create) return null;
            bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
        }
        if (bytes.Length != 32) throw new InvalidDataException("Invalid hosted account credential.");
        hostedCredential = BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        return hostedCredential;
    }

    async Task<HostedReply> HostedRequest(string method,string path,string credential = null) {
        using (var request = new HttpRequestMessage(new HttpMethod(method),new Uri(HostedOrigin,path))) {
            if (credential != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",credential);
            using (var response = await HostedClient.SendAsync(request)) {
                var result = new JavaScriptSerializer().Deserialize<HostedReply>(await response.Content.ReadAsStringAsync());
                if (result == null) throw new InvalidDataException("Invalid hosted service response.");
                result.Status = response.StatusCode;
                return result;
            }
        }
    }

    sealed class GitHubRelease {
        public string tag_name { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public GitHubAsset[] assets { get; set; }
    }

    sealed class GitHubAsset {
        public string name { get; set; }
        public string state { get; set; }
    }

    static Uri ReadReleaseDownload(string json,out Version version) {
        var release = new JavaScriptSerializer().Deserialize<GitHubRelease>(json);
        if (release == null || release.draft || release.prerelease ||
            !System.Text.RegularExpressions.Regex.IsMatch(release.tag_name ?? "",@"^v?[0-9]+[.][0-9]+[.][0-9]+$") ||
            !Version.TryParse(release.tag_name.TrimStart('v'),out version) ||
            release.assets == null || !release.assets.Any(asset => asset != null && asset.name == "PERSEUS.exe" && asset.state == "uploaded"))
            throw new InvalidDataException("The latest release has no published PERSEUS executable.");
        return new Uri("https://github.com/" + ReleaseRepository + "/releases/download/" + release.tag_name + "/PERSEUS.exe");
    }

    bool checkingForUpdates;
    async void CheckGitHubUpdate(bool manual) {
        if (Offline) {
            if (manual) MessageBox.Show(this,T("Updates are unavailable in offline mode."),Text);
            return;
        }
        if (checkingForUpdates) return;
        checkingForUpdates = true;
        try {
            string json;
            using (var request = new HttpRequestMessage(HttpMethod.Get,
                "https://api.github.com/repos/" + ReleaseRepository + "/releases/latest")) {
                request.Headers.UserAgent.ParseAdd("PERSEUS/" + LauncherBuild.Version);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                using (var response = await HostedClient.SendAsync(request)) {
                    if (IsDisposed) return;
                    if (response.StatusCode == HttpStatusCode.NotFound) {
                        if (manual) MessageBox.Show(this,T("No public PERSEUS release is available yet."),Text);
                        return;
                    }
                    response.EnsureSuccessStatusCode();
                    json = await response.Content.ReadAsStringAsync();
                }
            }
            if (IsDisposed) return;
            Version latest;
            var download = ReadReleaseDownload(json,out latest);
            if (latest <= new Version(LauncherBuild.Version)) {
                if (manual) MessageBox.Show(this,T("PERSEUS is up to date."),Text);
                return;
            }
            if (MessageBox.Show(this,String.Format(T("PERSEUS {0} is available. Open the official download?"),latest),
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Information) == DialogResult.Yes)
                OpenTarget(download.AbsoluteUri);
        } catch (Exception ex) {
            if (manual && !IsDisposed) Error(T("Could not check GitHub for updates."),ex);
        } finally { checkingForUpdates = false; }
    }

    void ShowHostedFriends(bool hasProfile) {
        if (!hasProfile) return;
        var status = Copy("Loading online friends…",10,Muted);
        Pages.Controls.Add(status);
        var sections = Pages;
        var list = new Panel { Height = 1, Margin = new Padding(0,0,0,12) };
        Pages.Controls.Add(list);
        bool loading = false;
        Action refresh = delegate {};
        Func<string,string,string,Task> change = async delegate(string method,string path,string credential) {
            try {
                var result = await HostedRequest(method,path,credential);
                if (status.IsDisposed) return;
                if (result.error != null) {
                    status.Text = T(result.error == "handle_taken" ? "That online handle is taken. Edit your profile to choose another." :
                        result.error == "handle_not_found" ? "No online profile has that handle." : "The friend service could not complete the request.");
                    return;
                }
                refresh();
            } catch (Exception ex) {
                if (!status.IsDisposed) status.Text = T("Could not reach the friend service.");
                WriteLog("Friend request failed: " + ex.GetType().Name);
            }
        };
        Action<string> register = async delegate(string handle) {
            try { await change("PUT","/v1/accounts/" + handle,HostedCredential(true)); }
            catch (Exception ex) { if (!status.IsDisposed) Error(T("Could not save your online account."),ex); }
        };
        var input = new TextBox { MaxLength = 33, AccessibleName = T("Friend handle") };
        SetFriendsHint(input,"Friend handle");
        Action add = async delegate {
            string handle = input.Text.Trim();
            if (handle.StartsWith("@",StringComparison.Ordinal)) handle = handle.Substring(1);
            if (!ValidHandle(handle)) { status.Text = T("Enter a valid handle."); return; }
            await change("PUT","/v1/friends/" + handle.ToLowerInvariant(),HostedCredential(false));
        };
        var controls = Row(FrameInput(input,235),Action("Add friend",add,true));
        var activate = Row(Action("Create online profile",delegate { register(Data.ProfileHandle.ToLowerInvariant()); },true));
        var retry = Row(Action("Refresh friends",delegate { refresh(); }));
        sections.Controls.SetChildIndex(AddHostedRow(sections,controls),sections.Controls.IndexOf(list));
        sections.Controls.SetChildIndex(AddHostedRow(sections,activate),sections.Controls.IndexOf(list));
        sections.Controls.SetChildIndex(AddHostedRow(sections,retry),sections.Controls.IndexOf(list));
        refresh = async delegate {
            if (loading || status.IsDisposed || Offline) return;
            loading = true;
            try {
                string credential = HostedCredential(false);
                HostedReply response = credential == null ? null : await HostedRequest("GET","/v1/friends",credential);
                if (status.IsDisposed) return;
                bool connected = response != null && response.Status == HttpStatusCode.OK;
                controls.Visible = connected;
                activate.Visible = !connected && (response == null || response.Status == HttpStatusCode.Unauthorized);
                if (!connected) {
                    status.Text = T(activate.Visible ? "Create an online profile to send and receive friend requests." : "Could not reach the friend service.");
                    return;
                }
                status.Text = String.Format(InterfaceCulture,T("{0} online in PERSEUS"),response.online);
                foreach (Control child in list.Controls.Cast<Control>().ToArray()) child.Dispose();
                int top = 0;
                foreach (var friend in response.friends ?? new HostedFriend[0]) {
                    if (!ValidHandle(friend.handle)) continue;
                    var handle = friend.handle;
                    var row = Row(Copy("@" + handle + " · " + T(friend.state == "friend" ?
                        (friend.online ? "Online" : "Offline") : friend.state == "incoming" ? "Incoming request" : "Request sent"),10,Ink,true));
                    row.Location = new System.Drawing.Point(0,top);
                    if (friend.state == "incoming") row.Controls.Add(Action("Accept",async delegate {
                        await change("POST","/v1/friends/" + handle + "/accept",credential);
                    },true));
                    row.Controls.Add(Action(friend.state == "friend" ? "Remove" : "Dismiss",async delegate {
                        await change("DELETE","/v1/friends/" + handle,credential);
                    }));
                    list.Controls.Add(row);
                    top += 48;
                }
                list.Height = Math.Max(1,top);
                Fit();
            } catch (Exception ex) {
                if (!status.IsDisposed) status.Text = T("Could not reach the friend service.");
                WriteLog("Friends refresh failed: " + ex.GetType().Name);
            } finally { loading = false; }
        };
        controls.Visible = false;
        activate.Visible = false;
        var timer = new Timer { Interval = 30000 + new Random().Next(5000) };
        timer.Tick += delegate { if (Visible && WindowState != FormWindowState.Minimized) refresh(); };
        status.Disposed += delegate { timer.Dispose(); };
        timer.Start();
        if (IsHandleCreated) BeginInvoke(refresh);
        else HandleCreated += delegate { if (!status.IsDisposed) BeginInvoke(refresh); };
    }

    static Control AddHostedRow(Control parent,Control row) {
        parent.Controls.Add(row);
        return row;
    }
}
