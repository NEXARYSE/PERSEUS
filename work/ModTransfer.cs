using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

static class ModTransfer {
    static readonly HttpClient Http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(2)};
    internal static async Task<HttpResponseMessage> Request(Uri uri,HttpMethod method,long? start,CancellationToken cancel) {
        for(int redirects=0;redirects<5;redirects++) {
            if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo.Length!=0)throw new IOException("Mod downloads require HTTPS.");
            using(var request=new HttpRequestMessage(method,uri)) {
                request.Headers.UserAgent.ParseAdd("PERSEUS/"+LauncherBuild.Version);
                if(start.HasValue)request.Headers.Range=new RangeHeaderValue(start.Value,null);
                var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
                if((int)response.StatusCode>=300 && (int)response.StatusCode<400 && response.Headers.Location!=null) {
                    uri=new Uri(uri,response.Headers.Location);response.Dispose();continue;
                }
                try {response.EnsureSuccessStatusCode();return response;}catch{response.Dispose();throw;}
            }
        }
        throw new IOException("Too many mod download redirects.");
    }
    internal static string[] Sources(string link,string game,string id) {
        if(link==null)throw new InvalidDataException("Mod download link missing.");
        if(link.StartsWith("cdn:mods/"+game+"/"+id+"/",StringComparison.Ordinal)) {
            string relative=link.Substring(4);ModCatalogInstaller.Relative(relative);
            string encoded=String.Join("/",relative.Split('/').Select(Uri.EscapeDataString));
            return new[]{"https://cdn-na.cbservers.dev/"+encoded,"https://cdn-eu.cbservers.dev/"+encoded,
                "https://cdn-na.cbservers.xyz/"+encoded,"https://cdn-weu.cbservers.xyz/"+encoded};
        }
        Uri uri;if(!Uri.TryCreate(link,UriKind.Absolute,out uri) || uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo.Length!=0)
            throw new InvalidDataException("Unsupported mod download link.");
        return new[]{uri.AbsoluteUri};
    }
    static async Task<long> Length(string[] mirrors,CancellationToken cancel) {
        Exception failure=null;
        foreach(string url in mirrors)try {
            using(var response=await Request(new Uri(url),HttpMethod.Head,null,cancel).ConfigureAwait(false)) {
                if(!response.Content.Headers.ContentLength.HasValue)throw new IOException("Mod part size is unavailable.");
                return response.Content.Headers.ContentLength.Value;
            }
        }catch(HttpRequestException ex){failure=ex;}catch(IOException ex){failure=ex;}
        throw new IOException("Could not determine the mod part size.",failure);
    }
    internal static async Task Download(ModCatalogInstaller.Blob blob,string destination,string game,string id,Action<long,string> progress,CancellationToken cancel) {
        if(progress==null)progress=delegate{};
        if(BlackOpsIIInstaller.ModHashMatches(destination,blob.Size,blob.Hash,cancel)){progress(blob.Size,"Verified cached download");return;}
        var sources=blob.Links.Select(link=>Sources(link,game,id)).ToArray();
        var sizes=new long[sources.Length];
        if(sizes.Length==1)sizes[0]=blob.Size;
        else for(int i=0;i<sizes.Length;i++)sizes[i]=await Length(sources[i],cancel).ConfigureAwait(false);
        if(sizes.Sum()!=blob.Size)throw new InvalidDataException("Split mod download size does not match its manifest.");
        string partial=destination+".part";ModCatalogInstaller.CheckPath(partial);
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        using(var output=new FileStream(partial,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,131072,true)) {
            if(output.Length>blob.Size)output.SetLength(0);
            long begin=0;
            for(int part=0;part<sources.Length;part++) {
                if(output.Length>=begin+sizes[part]){begin+=sizes[part];progress(output.Length,"Resuming cached download");continue;}
                Exception failure=null;bool finished=false;
                foreach(string source in sources[part]) {
                    for(int attempt=0;attempt<2 && !finished;attempt++)try {
                        cancel.ThrowIfCancellationRequested();
                        long have=Math.Max(0,output.Length-begin);
                        using(var response=await Request(new Uri(source),HttpMethod.Get,have>0?(long?)have:null,cancel).ConfigureAwait(false)) {
                            if(response.StatusCode==HttpStatusCode.PartialContent) {
                                var range=response.Content.Headers.ContentRange;
                                if(range==null || range.From!=have || range.To!=sizes[part]-1 || range.Length!=sizes[part])throw new IOException("Invalid mod resume range.");
                            } else if(response.StatusCode==HttpStatusCode.OK) {output.SetLength(begin);have=0;}
                            else throw new IOException("Invalid mod download response.");
                            if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=sizes[part]-have)throw new IOException("Mod source returned a different file size.");
                            output.Position=begin+have;
                            using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) {
                                var bytes=new byte[131072];int count;
                                while(true) {
                                    using(var idle=CancellationTokenSource.CreateLinkedTokenSource(cancel)) {
                                        idle.CancelAfter(TimeSpan.FromSeconds(90));
                                        count=await input.ReadAsync(bytes,0,bytes.Length,idle.Token).ConfigureAwait(false);
                                    }
                                    if(count==0)break;
                                    if(have+count>sizes[part])throw new IOException("Oversized mod download.");
                                    await output.WriteAsync(bytes,0,count,cancel).ConfigureAwait(false);have+=count;progress(begin+have,"Downloading mod files");
                                }
                            }
                            if(have!=sizes[part])throw new IOException("Mod download stopped early; downloaded bytes are retained for Retry.");
                            await output.FlushAsync(cancel).ConfigureAwait(false);finished=true;
                        }
                    }catch(Exception ex) {
                        cancel.ThrowIfCancellationRequested();
                        if(!(ex is IOException) && !(ex is HttpRequestException) && !(ex is OperationCanceledException))throw;
                        failure=ex;
                    }
                    if(finished)break;
                }
                if(!finished)throw new IOException("Could not download the mod; partial files are retained.",failure);
                begin+=sizes[part];
            }
        }
        if(!BlackOpsIIInstaller.ModHashMatches(partial,blob.Size,blob.Hash,cancel)){File.Delete(partial);throw new InvalidDataException("Mod download failed checksum verification. Retry downloads a fresh copy.");}
        if(File.Exists(destination))File.Replace(partial,destination,null);else File.Move(partial,destination);
    }
}
