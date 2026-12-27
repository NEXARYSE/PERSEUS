$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$source=@'
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
public static class MwResumeTest {
 sealed class BrokenStream:MemoryStream {
  bool stall;TaskCompletionSource<int> waiting=new TaskCompletionSource<int>();
  public BrokenStream(byte[] bytes,bool stall):base(bytes){this.stall=stall;}
  public override Task<int> ReadAsync(byte[] b,int o,int n,CancellationToken c) {
   if(stall)return waiting.Task;
   if(Position>=Length)throw new IOException("Simulated disconnect");
   return base.ReadAsync(b,o,n,c);
  }
  protected override void Dispose(bool disposing){waiting.TrySetException(new IOException("Connection closed"));base.Dispose(disposing);}
 }
 sealed class Mirror:HttpMessageHandler {
  public string Mode;public int Calls;public long SecondOffset=-1;public byte[] Data;
  public Mirror(string mode,byte[] data){Mode=mode;Data=data;}
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage q,CancellationToken c) {
   Calls++;var enumerator=q.Headers.Range.Ranges.GetEnumerator();enumerator.MoveNext();var range=enumerator.Current;
   long from=range.From.Value,to=range.To.Value;if(Calls==2)SecondOffset=from;
   var response=new HttpResponseMessage(Mode=="ignore"?HttpStatusCode.OK:HttpStatusCode.PartialContent);
   byte[] bytes=new byte[to-from+1];Array.Copy(Data,from,bytes,0,bytes.Length);
   if(Calls==1 && Mode=="drop") {byte[] partial=new byte[8];Array.Copy(bytes,partial,8);response.Content=new StreamContent(new BrokenStream(partial,false));}
   else if(Calls==1 && (Mode=="stall" || Mode=="cancel"))response.Content=new StreamContent(new BrokenStream(new byte[0],true));
   else response.Content=new ByteArrayContent(bytes);
   response.Content.Headers.ContentLength=bytes.Length;
   response.Content.Headers.ContentRange=new ContentRangeHeaderValue(Mode=="wrong"?from+1:from,to,Data.Length);
   return Task.FromResult(response);
  }
 }
 static Task RunDownload(Assembly a,HttpClient http,string path,int length,CancellationToken cancel) {
  return (Task)a.GetType("ModernWarfareInstaller").GetMethod("Download",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{http,"http://fixture.invalid/game.zip",path,(long)length,null,cancel,100,1,32L});
 }
 static void Equal(byte[] a,byte[] b){if(a.Length!=b.Length)throw new Exception("Length mismatch");for(int i=0;i<a.Length;i++)if(a[i]!=b[i])throw new Exception("Data mismatch");}
 public static void Run(string exe,string root) {
  var a=Assembly.LoadFrom(exe);Directory.CreateDirectory(root);byte[] data=new byte[128];for(int i=0;i<data.Length;i++)data[i]=(byte)i;
  foreach(string mode in new[]{"normal","drop","stall","ignore","wrong","cancel"}) {
   string path=Path.Combine(root,mode+".zip");byte[] prefix=new byte[16];Array.Copy(data,prefix,16);File.WriteAllBytes(path,prefix);
   using(var mirror=new Mirror(mode,data))using(var http=new HttpClient(mirror))using(var cancel=new CancellationTokenSource()) {
    if(mode=="cancel")cancel.CancelAfter(50);
    bool failed=false;try{RunDownload(a,http,path,data.Length,cancel.Token).GetAwaiter().GetResult();}catch(Exception){failed=true;}
    if(mode=="ignore" || mode=="wrong" || mode=="cancel") {if(!failed)throw new Exception(mode+" should fail");Equal(prefix,File.ReadAllBytes(path));}
    else {if(failed)throw new Exception(mode+" should recover");Equal(data,File.ReadAllBytes(path));}
    if(mode=="drop" && mirror.SecondOffset!=24)throw new Exception("Dropped connection did not resume from saved bytes");
    if(mode=="stall" && mirror.SecondOffset!=16)throw new Exception("Stalled read did not reconnect");
   }
  }
 }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies System.Net.Http
$root=Join-Path $PSScriptRoot ('test-mw-resume-'+[guid]::NewGuid().ToString('N'))
[MwResumeTest]::Run((Join-Path $PSScriptRoot 'PERSEUS.exe'),$root)
Write-Output 'PASS: chunked resume, disconnect recovery, stalled-read timeout, prompt cancellation, and preservation on ignored or invalid ranges.'
