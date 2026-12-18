using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class Launcher {
    static readonly string PresenceApplicationId = ReadPresenceApplicationId();
    CancellationTokenSource presenceRun;

    static string ReadPresenceApplicationId() {
        using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("PerseusPresenceId.txt")) {
            if (stream == null) return null;
            using (var reader = new StreamReader(stream)) {
                string id = reader.ReadToEnd().Trim();
                return Regex.IsMatch(id,@"^[0-9]{17,20}$") ? id : null;
            }
        }
    }

    void RefreshDiscordPresence() {
        if (PresenceApplicationId == null || HostedSelfTest) return;
        if (Offline || Data.DisableDiscordPresence) {
            StopDiscordPresence();
        } else if (presenceRun == null) {
            presenceRun = new CancellationTokenSource();
            var stop = presenceRun;
            var token = stop.Token;
            Task.Run(async delegate {
                try { await DiscordPresence.Run(PresenceApplicationId,token).ConfigureAwait(false); }
                finally { stop.Dispose(); }
            });
        }
    }

    void StopDiscordPresence() {
        var stop = presenceRun;
        presenceRun = null;
        if (stop != null) {
            try { stop.Cancel(); }
            catch (ObjectDisposedException) {}
        }
    }
}

static class DiscordPresence {
    const int Handshake = 0, Frame = 1, Close = 2, Ping = 3, Pong = 4;

    public static async Task Run(string applicationId,CancellationToken stop) {
        int pid;
        using (var process = Process.GetCurrentProcess()) pid = process.Id;
        try {
            while (!stop.IsCancellationRequested) {
                for (int index=0;index<10 && !stop.IsCancellationRequested;index++) {
                    using (var pipe = new NamedPipeClientStream(".","discord-ipc-" + index,PipeDirection.InOut,PipeOptions.Asynchronous))
                    using (stop.Register(delegate { pipe.Dispose(); })) {
                        try {
                            pipe.Connect(100);
                            await RunSession(pipe,applicationId,pid,stop).ConfigureAwait(false);
                            break;
                        } catch (TimeoutException) {
                        } catch (IOException) {
                            if (pipe.IsConnected) break;
                        } catch (UnauthorizedAccessException) {
                        } catch (ObjectDisposedException) {
                            if (stop.IsCancellationRequested) return;
                        }
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(15),stop).ConfigureAwait(false);
            }
        } catch (OperationCanceledException) {}
    }

    internal static async Task RunSession(Stream pipe,string applicationId,int pid,CancellationToken stop) {
        var json = new JavaScriptSerializer { MaxJsonLength = 65536 };
        using (var handshakeTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop)) {
            handshakeTimeout.CancelAfter(5000);
            var token = handshakeTimeout.Token;
            try {
                await WritePacket(pipe,Handshake,Encoding.UTF8.GetBytes(json.Serialize(new { v=1, client_id=applicationId })),token).ConfigureAwait(false);
                var ready = await ReadMessage(pipe,json,token).ConfigureAwait(false);
                if (ready == null || !Equals(ready.GetValueOrDefault("evt"),"READY")) return;
                string nonce = Guid.NewGuid().ToString("N");
                var activity = new { cmd="SET_ACTIVITY", args=new { pid, activity=new { details="Using the PERSEUS launcher" } }, nonce };
                await WritePacket(pipe,Frame,Encoding.UTF8.GetBytes(json.Serialize(activity)),token).ConfigureAwait(false);
                Dictionary<string,object> response;
                do {
                    response = await ReadMessage(pipe,json,token).ConfigureAwait(false);
                    if (response == null || Equals(response.GetValueOrDefault("evt"),"ERROR")) return;
                } while (!Equals(response.GetValueOrDefault("nonce"),nonce));
            } catch (OperationCanceledException) {
                if (stop.IsCancellationRequested) throw;
                return;
            }
        }
        while (await ReadMessage(pipe,json,stop).ConfigureAwait(false) != null) {}
    }

    static object GetValueOrDefault(this Dictionary<string,object> message,string key) {
        object value;
        return message.TryGetValue(key,out value) ? value : null;
    }

    static async Task<Dictionary<string,object>> ReadMessage(Stream pipe,JavaScriptSerializer json,CancellationToken token) {
        var header = new byte[8];
        while (await ReadExactly(pipe,header,token).ConfigureAwait(false)) {
            int opcode = BitConverter.ToInt32(header,0);
            int size = BitConverter.ToInt32(header,4);
            if (size < 0 || size > 65536) return null;
            var body = new byte[size];
            if (!await ReadExactly(pipe,body,token).ConfigureAwait(false) || opcode == Close) return null;
            if (opcode == Ping) {
                await WritePacket(pipe,Pong,body,token).ConfigureAwait(false);
                continue;
            }
            if (opcode != Frame) continue;
            try { return json.DeserializeObject(Encoding.UTF8.GetString(body)) as Dictionary<string,object>; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }
        return null;
    }

    static async Task<bool> ReadExactly(Stream pipe,byte[] buffer,CancellationToken token) {
        int offset = 0;
        while (offset < buffer.Length) {
            int count = await pipe.ReadAsync(buffer,offset,buffer.Length-offset,token).ConfigureAwait(false);
            if (count == 0) return false;
            offset += count;
        }
        return true;
    }

    static Task WritePacket(Stream pipe,int opcode,byte[] body,CancellationToken token) {
        var buffer = new byte[8+body.Length];
        Buffer.BlockCopy(BitConverter.GetBytes(opcode),0,buffer,0,4);
        Buffer.BlockCopy(BitConverter.GetBytes(body.Length),0,buffer,4,4);
        Buffer.BlockCopy(body,0,buffer,8,body.Length);
        return pipe.WriteAsync(buffer,0,buffer.Length,token);
    }
}
