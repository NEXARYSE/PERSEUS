using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Networking prerequisite only. Does not install, patch, or start a game client.
static class RadminVpn {
    internal const string Url = "https://download.radmin-vpn.com/download/files/Radmin_VPN_2.1.4952.2.exe";
    internal const string Sha256 = "717A87141FD703BB58BB730D3282E31055BF4EA9C319177ADE9B793974A7D5A4";
    internal const long Bytes = 55371080;
    internal static string InstalledExecutable() {
        foreach (var root in new[] {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}) {
            if (String.IsNullOrWhiteSpace(root)) continue;
            string file = Path.Combine(root, "Radmin VPN", "RvRvpnGui.exe");
            if (File.Exists(file)) return file;
        }
        return null;
    }
    internal static bool Verified(string file) {
        return File.Exists(file) && new FileInfo(file).Length == Bytes &&
            LauncherContent.FileHash(file).Equals(Sha256, StringComparison.OrdinalIgnoreCase);
    }
    internal static async Task<string> Download(IProgress<int> progress, CancellationToken token) {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Coldfront", "downloads", "radmin");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "Radmin_VPN_2.1.4952.2.exe");
        if (Verified(file)) return file;
        string stage = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".part");
        try {
            using (var http = new HttpClient {Timeout = TimeSpan.FromMinutes(5)})
            using (var response = await http.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false)) {
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage.RequestUri.Scheme != "https" ||
                    response.RequestMessage.RequestUri.Host != "download.radmin-vpn.com" ||
                    (response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value != Bytes))
                    throw new IOException("The official Radmin installer changed. Update PERSEUS before retrying.");
                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true)) {
                    byte[] buffer = new byte[131072]; long total = 0; int read;
                    while (true) {
                        using (var idle = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                            idle.CancelAfter(TimeSpan.FromSeconds(60));
                            read = await input.ReadAsync(buffer, 0, buffer.Length, idle.Token).ConfigureAwait(false);
                        }
                        if (read == 0) break;
                        total += read;
                        if (total > Bytes) throw new IOException("Unexpected Radmin installer size.");
                        await output.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                        if (progress != null) progress.Report((int)(100 * total / Bytes));
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            if (!Verified(stage)) throw new IOException("Radmin installer verification failed. Nothing was launched.");
            if (File.Exists(file)) File.Replace(stage, file, null); else File.Move(stage, file);
            return file;
        } finally { if (File.Exists(stage)) File.Delete(stage); }
    }
    internal static ProcessStartInfo InstallerStartInfo(string file) {
        if (!Verified(file)) throw new IOException("Radmin installer verification failed. Nothing was launched.");
        return new ProcessStartInfo(file) {UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file)};
    }
}

partial class Launcher {
    void ShowMwiiiNetworkingSetup() {
        using (var dialog = CatalogDialog("Required MWIII networking setup", 560, 360))
        using (var cancel = new CancellationTokenSource()) {
            var explanation = Copy("Radmin VPN is required for this LAN workflow. PERSEUS downloads the official installer and opens it; Windows approval may be required.\n\nIn Radmin, select Join Network and enter NEXAVERSE with the password supplied by your host. All players must join the same network. First-time joining is manual; no automatic join is claimed.\n\nThis step configures networking only. MWIII client installation and launch are not enabled here.", 10, Muted);
            explanation.AutoSize = false; explanation.SetBounds(24, 66, 510, 158);
            var status = Copy("", 10, Ink); status.SetBounds(24, 231, 510, 25); status.AutoSize = false;
            var progress = new ProgressBar {Minimum = 0, Maximum = 100}; progress.SetBounds(24, 263, 510, 15);
            var install = Action("Download and install Radmin", delegate {}, true);
            var refresh = Action("Refresh status", delegate {});
            install.SetBounds(24, 293, 310, 40); install.AutoSize = false;
            refresh.SetBounds(350, 293, 184, 40); refresh.AutoSize = false;
            bool busy = false;
            System.Action update = delegate {
                bool installed = RadminVpn.InstalledExecutable() != null;
                status.Text = installed ? "Radmin installed. Network membership must be checked in Radmin." : "Required: Radmin VPN is not installed.";
                install.Text = installed ? "Open Radmin VPN" : "Download and install Radmin";
                install.Enabled = installed || !Offline;
            };
            refresh.Click += delegate { if (!busy) update(); };
            install.Click += async delegate {
                if (busy) return;
                try {
                    string installed = RadminVpn.InstalledExecutable();
                    if (installed != null) { OpenTarget(installed); return; }
                    if (Offline) throw new IOException("Connect to the internet to download Radmin VPN.");
                    busy = true; install.Enabled = refresh.Enabled = false;
                    status.Text = "Downloading and verifying official Radmin VPN installer...";
                    string file = await RadminVpn.Download(new Progress<int>(value => {if (!dialog.IsDisposed) progress.Value = value;}), cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    if (dialog.IsDisposed) return;
                    Process.Start(RadminVpn.InstallerStartInfo(file));
                    WriteLog("Opened verified official Radmin VPN installer.");
                    status.Text = "Complete the installer, then select Refresh status.";
                } catch (OperationCanceledException) { }
                catch (Exception ex) { WriteLog("Radmin setup failed: " + ex.Message); if (!dialog.IsDisposed) status.Text = "Radmin setup failed: " + ex.Message; }
                finally { busy = false; if (!dialog.IsDisposed) {install.Enabled = refresh.Enabled = true;} }
            };
            dialog.FormClosing += delegate { cancel.Cancel(); };
            dialog.Controls.AddRange(new Control[] {explanation, status, progress, install, refresh});
            update(); dialog.ShowDialog(this);
        }
    }
}
