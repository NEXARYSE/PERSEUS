using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        public long size { get; set; }
        public string digest { get; set; }
    }

    static Uri ReadReleaseDownload(string json,out Version version) {
        GitHubAsset asset;
        return ReadReleaseDownload(json,out version,out asset);
    }

    static Uri ReadReleaseDownload(string json,out Version version,out GitHubAsset asset) {
        var release = new JavaScriptSerializer().Deserialize<GitHubRelease>(json);
        if (release == null || release.draft || release.prerelease ||
            !System.Text.RegularExpressions.Regex.IsMatch(release.tag_name ?? "",@"^v?[0-9]+[.][0-9]+[.][0-9]+$") ||
            !Version.TryParse(release.tag_name.TrimStart('v'),out version) ||
            release.assets == null || !release.assets.Any(entry => entry != null && entry.name == "PERSEUS.exe" && entry.state == "uploaded"))
            throw new InvalidDataException("The latest release has no published PERSEUS executable.");
        asset = release.assets.First(entry => entry != null && entry.name == "PERSEUS.exe" && entry.state == "uploaded");
        return new Uri("https://github.com/" + ReleaseRepository + "/releases/download/" + release.tag_name + "/PERSEUS.exe");
    }

    static bool ValidUpdateDigest(string digest) {
        return System.Text.RegularExpressions.Regex.IsMatch(digest ?? "",@"\Asha256:[a-fA-F0-9]{64}\z");
    }

    static bool UpdateHashMatches(string path,string digest) {
        if (!ValidUpdateDigest(digest)) return false;
        using (var algorithm = SHA256.Create())
        using (var stream = File.OpenRead(path)) {
            var actual = BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-","");
            return String.Equals(actual,digest.Substring(7),StringComparison.OrdinalIgnoreCase);
        }
    }

    static async Task DownloadLauncherUpdate(Uri url,GitHubAsset asset,string stage,IProgress<long> progress) {
        if (asset.size <= 0 || asset.size > 128 * 1024 * 1024 || !ValidUpdateDigest(asset.digest))
            throw new InvalidDataException("The update is missing a valid size or SHA-256 checksum.");
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
        using (var output = new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)) {
            long received = 0;
            long lastReported = 0;
            int redirects = 0;
            var buffer = new byte[65536];
            while (received < asset.size) {
                if (url.Scheme != "https" || url.UserInfo.Length != 0 || !url.IsDefaultPort ||
                    !new[] {"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}.Contains(url.Host))
                    throw new InvalidDataException("GitHub returned an unexpected update download location.");
                using (var request = new HttpRequestMessage(HttpMethod.Get,url))
                using (var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(90))) {
                    request.Headers.Range = new RangeHeaderValue(received,received + Math.Min(4L * 1024 * 1024,asset.size - received) - 1);
                    using (var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false))
                    using (timeout.Token.Register(response.Dispose)) {
                        int status = (int)response.StatusCode;
                        if (status >= 300 && status < 400 && response.Headers.Location != null) {
                            if (++redirects > 4) throw new IOException("Too many redirects while downloading the update.");
                            url = new Uri(url,response.Headers.Location);
                            continue;
                        }
                        response.EnsureSuccessStatusCode();
                        long end = asset.size;
                        if (response.StatusCode == HttpStatusCode.PartialContent) {
                            var range = response.Content.Headers.ContentRange;
                            if (range == null || range.From != received || !range.To.HasValue || range.To.Value < received ||
                                range.To.Value >= asset.size || range.Length != asset.size)
                                throw new InvalidDataException("GitHub returned an unexpected update range.");
                            end = range.To.Value + 1;
                        } else if (response.StatusCode != HttpStatusCode.OK || received != 0) {
                            throw new InvalidDataException("GitHub did not resume the update download.");
                        }
                        using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) {
                            int count;
                            while ((count = await input.ReadAsync(buffer,0,buffer.Length,timeout.Token).ConfigureAwait(false)) > 0) {
                                if (count > end - received) throw new InvalidDataException("The update exceeded its published range.");
                                await output.WriteAsync(buffer,0,count,timeout.Token).ConfigureAwait(false);
                                received += count;
                                if (received == asset.size || received - lastReported >= 65536) {
                                    if (progress != null) progress.Report(received);
                                    lastReported = received;
                                }
                            }
                            if (received != end) throw new InvalidDataException("The update download ended early.");
                        }
                    }
                }
            }
        }
        if (!UpdateHashMatches(stage,asset.digest)) throw new InvalidDataException("The update failed its SHA-256 check.");
    }

    sealed class UpdateReceipt {
        public string target {get;set;} public string digest {get;set;} public string previousDigest {get;set;}
        public int helperPid {get;set;}
    }
    static string UpdateStagePath(string target) { return Path.GetFullPath(target)+".perseus.pending"; }
    static string UpdateBackupPath(string target) { return Path.GetFullPath(target)+".perseus.previous"; }
    static void CheckUpdatePath(string path) {
        for(var parent=new DirectoryInfo(Path.GetDirectoryName(path));parent!=null;parent=parent.Parent)
            if(parent.Exists && (parent.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Updates cannot use linked folders.");
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Updates cannot replace linked files.");
    }
    static string UpdateWorkDirectory(string target) {
        string key;
        using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(target).ToUpperInvariant()))).Replace("-","");
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Coldfront","updates",key);
        CheckUpdatePath(Path.Combine(path,"update.lock"));Directory.CreateDirectory(path);return path;
    }
    static string ShaDigest(string path) { return "sha256:"+LauncherContent.FileHash(path); }
    static void WriteUpdateReceipt(string directory,UpdateReceipt receipt) {
        string path=Path.Combine(directory,"receipt.json"),temp=path+".part";CheckUpdatePath(path);CheckUpdatePath(temp);
        File.WriteAllText(temp,new JavaScriptSerializer().Serialize(receipt));
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    static int ApplyDownloadedUpdate(string pid,string target,string stage,string digest) {
        try {
            int processId;
            if (!Int32.TryParse(pid,out processId) || processId <= 0 ||
                !Path.IsPathRooted(target) || !Path.IsPathRooted(stage) ||
                !String.Equals(UpdateStagePath(target),Path.GetFullPath(stage),StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(target) || !UpdateHashMatches(stage,digest)) return 2;
            CheckUpdatePath(target);CheckUpdatePath(stage);CheckUpdatePath(UpdateBackupPath(target));
            string directory=UpdateWorkDirectory(target);
            string helper=Path.Combine(directory,"PERSEUS.updater.exe");
            if(!String.Equals(Path.GetFullPath(Application.ExecutablePath),helper,StringComparison.OrdinalIgnoreCase))return 2;
            Process previous;
            try { previous = Process.GetProcessById(processId); }
            catch (ArgumentException) { previous = null; }
            using (previous) {
                if (previous != null && !previous.WaitForExit(30000)) return 3;
            }
            using(var lease=new FileStream(Path.Combine(directory,"update.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                string backup=UpdateBackupPath(target);
                // One rollback copy per installed launcher, never one per update.
                if(File.Exists(backup))throw new IOException("An earlier update still needs to finish. Restart PERSEUS before updating again.");
                var receipt=new UpdateReceipt{target=Path.GetFullPath(target),digest=digest,previousDigest=ShaDigest(target),helperPid=Process.GetCurrentProcess().Id};
                WriteUpdateReceipt(directory,receipt);
                File.Replace(stage,target,backup);
                try {
                    using(var launched=Process.Start(new ProcessStartInfo(target){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=true})) {
                        if(launched==null)throw new IOException("The updated launcher did not start.");
                        if(launched.WaitForExit(5000) && launched.ExitCode!=0)throw new IOException("The updated launcher exited before startup completed.");
                    }
                } catch {
                    if(UpdateHashMatches(backup,receipt.previousDigest)) {
                        File.Replace(backup,target,null);
                        File.Delete(Path.Combine(directory,"receipt.json"));
                        using(Process.Start(new ProcessStartInfo(target){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=true})) {}
                    }
                    throw;
                }
            }
            return 0;
        } catch (Exception ex) {
            MessageBox.Show("PERSEUS could not apply the update. " + ex.Message,"PERSEUS",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }

    static async Task FinishLauncherUpdate() {
        await FinishLauncherUpdateAt(Application.ExecutablePath);
        // The old updater did not leave receipts. Recognize only exact shipped
        // 1.0.66/1.0.67 bytes and its generated filenames, never user's EXEs.
        await Task.Run(()=>CleanupLegacyUpdateFiles(Application.ExecutablePath));
    }
    internal static void CleanupLegacyUpdateFiles(string target) {
        var known=new[]{"e971fdb11a473aefabb73c5b590db5a6f14732a407f1e3e2b2e65d45da04f577",
            "54c55c6a1a59775835ab7a95a9c14cee0e41b3363a53b6609470e3273874a54b"};
        foreach(var directory in new[]{Path.GetDirectoryName(target),Path.GetTempPath()}.Distinct(StringComparer.OrdinalIgnoreCase)) {
            try {
                foreach(string path in Directory.GetFiles(directory,"*perseus-update-*",SearchOption.TopDirectoryOnly)) {
                    string name=Path.GetFileName(path);
                    if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"\A(?:perseus-update-[a-f0-9]{32}\.exe|\.perseus-update-[a-f0-9]{32}\.tmp\.previous)\z"))continue;
                    try {CheckUpdatePath(path);if(known.Contains(LauncherContent.FileHash(path)))File.Delete(path);}
                    catch(IOException){}catch(UnauthorizedAccessException){}
                }
            } catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static async Task FinishLauncherUpdateAt(string target) {
        try {
            string directory=UpdateWorkDirectory(target),receiptPath=Path.Combine(directory,"receipt.json");
            if(!File.Exists(receiptPath))return;
            CheckUpdatePath(receiptPath);
            if(new FileInfo(receiptPath).Length>8192)return;
            var receipt=new JavaScriptSerializer().Deserialize<UpdateReceipt>(File.ReadAllText(receiptPath));
            if(receipt==null || !String.Equals(receipt.target,target,StringComparison.OrdinalIgnoreCase) || !UpdateHashMatches(target,receipt.digest))return;
            for(int attempt=0;attempt<100;attempt++) {
                try {
                    using(var lease=new FileStream(Path.Combine(directory,"update.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
                        string backup=UpdateBackupPath(target),helper=Path.Combine(directory,"PERSEUS.updater.exe"),stage=UpdateStagePath(target);
                        CheckUpdatePath(backup);CheckUpdatePath(helper);CheckUpdatePath(stage);
                        if(File.Exists(backup)) {if(!UpdateHashMatches(backup,receipt.previousDigest))return;File.Delete(backup);}
                        if(File.Exists(helper))File.Delete(helper);
                        if(File.Exists(stage)) {if(!UpdateHashMatches(stage,receipt.digest))return;File.Delete(stage);}
                        File.Delete(receiptPath);return;
                    }
                } catch(IOException) {}
                await Task.Delay(100);
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
    }

    bool checkingForUpdates;
    async void CheckGitHubUpdate(bool manual) {
        if (Offline) {
            if (manual) MessageBox.Show(this,T("Updates are unavailable in offline mode."),Text);
            return;
        }
        if (checkingForUpdates) return;
        checkingForUpdates = true;
        string stage = null;
        FileStream updateLease=null;
        bool handedOff = false;
        bool downloading = false;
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
            GitHubAsset asset;
            var download = ReadReleaseDownload(json,out latest,out asset);
            if (latest <= new Version(LauncherBuild.Version)) {
                if (manual) MessageBox.Show(this,T("PERSEUS is up to date."),Text);
                return;
            }
            if (CatalogDownload != null) {
                if (manual) MessageBox.Show(this,"Finish or cancel the current game installation before updating PERSEUS.",Text);
                return;
            }
            string target = Application.ExecutablePath;
            string updateDirectory=UpdateWorkDirectory(target);
            updateLease=new FileStream(Path.Combine(updateDirectory,"update.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            if(File.Exists(UpdateBackupPath(target)))throw new IOException("Restart PERSEUS to finish the previous update first.");
            stage=UpdateStagePath(target);CheckUpdatePath(stage);
            if(File.Exists(stage))File.Delete(stage);
            using (var progressWindow = CatalogDialog("PERSEUS update",480,166)) {
                progressWindow.ControlBox = false;
                var status = new Label { Text = "Downloading PERSEUS " + latest, AutoSize = false,
                    ForeColor = Ink, Location = new System.Drawing.Point(24,62), Width = 430, Height = 25 };
                var meter = new ProgressBar { Minimum = 0, Maximum = 100, Location = new System.Drawing.Point(25,97),
                    Width = 430, Height = 24 };
                progressWindow.Controls.AddRange(new Control[] {status,meter});
                var progress = new Progress<long>(received => {
                    if (progressWindow.IsDisposed) return;
                    meter.Value = (int)(100 * received / asset.size);
                    status.Text = received == asset.size ? "Verifying update…" :
                        "Downloading PERSEUS " + latest + "   ·   " + TransferSize(received) + " / " + TransferSize(asset.size);
                });
                downloading = true;
                progressWindow.Show(this);
                await DownloadLauncherUpdate(download,asset,stage,progress);
            }
            if (IsDisposed || CatalogDownload != null || Offline) return;
            if (MessageBox.Show(this,String.Format("PERSEUS {0} is ready. Restart to install the update?",latest),
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Information) != DialogResult.Yes) return;
            string helper=Path.Combine(updateDirectory,"PERSEUS.updater.exe");CheckUpdatePath(helper);
            File.Copy(target,helper,true);
            using (var process = Process.GetCurrentProcess()) {
                var args = String.Format("--apply-update {0} \"{1}\" \"{2}\" {3}",process.Id,target,stage,asset.digest);
                using (Process.Start(new ProcessStartInfo(helper,args) { UseShellExecute = false, CreateNoWindow = true })) {}
            }
            handedOff = true;
            Close();
        } catch (Exception ex) {
            if ((manual || downloading) && !IsDisposed) Error(downloading ? "Could not download the PERSEUS update." :
                T("Could not check GitHub for updates."),ex);
        } finally {
            if(updateLease!=null)updateLease.Dispose();
            if (!handedOff && stage != null) {
                try { File.Delete(stage); } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
            checkingForUpdates = false;
        }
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
