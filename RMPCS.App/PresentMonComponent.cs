using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using RMPCS.Core;

namespace RMPCS.App;
internal static class PresentMonComponent
{
    internal const string Version = "2.6.0";
    internal const string Url = "https://github.com/GameTechDev/PresentMon/releases/download/v2.6.0/PresentMon-2.6.0-x64.exe";
    internal const string Hash = "b2a706bc6ad475749e3b7e3409263aa1e6906d45bdcf993f6dbc0f660188f1af";
    internal const int Size = 980320;
    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RMPCS-GamingComponents");
    internal static string FilePath => Path.Combine(Root,"PresentMon-2.6.0-x64.exe");
    internal static FileStream OpenVerified()
    {
        SensorComponents.AssertProtected(Root); SensorComponents.AssertProtected(FilePath);
        var file = new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read);
        try { if(file.Length!=Size || !Convert.ToHexString(SHA256.HashData(file)).Equals(Hash,StringComparison.OrdinalIgnoreCase))throw new IOException("PresentMon does not match the reviewed build. Use Download verified frame capture support again.");file.Position=0;return file; }
        catch { file.Dispose(); throw; }
    }
    internal static async Task Install(CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        SensorComponents.PrepareProtectedFolder(Root);
        string temporary=Path.Combine(Root,"download-"+Guid.NewGuid().ToString("N")+".tmp");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false};
            using var client=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};var current=new Uri(Url);
            using(var destination=SensorComponents.CreateProtectedFile(temporary))
            {
                bool complete=false;
                for(int hop=0;hop<5;hop++)
                {
                    if(!UpdatePackage.AllowedHost(current))throw new IOException("PresentMon download left the approved GitHub hosts.");
                    using var request=new HttpRequestMessage(HttpMethod.Get,current);request.Headers.UserAgent.ParseAdd("RMPCS/"+MainWindow.AppVersion);
                    using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);
                    if(response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                    {var location=response.Headers.Location??throw new IOException("Incomplete download redirect.");current=location.IsAbsoluteUri?location:new Uri(current,location);continue;}
                    response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength is long length && length!=Size)throw new IOException("Unexpected PresentMon download size.");
                    using var source=await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);byte[] buffer=new byte[32768];int read,total=0;using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    while((read=await source.ReadAsync(buffer,deadline.Token).ConfigureAwait(false))>0)
                    {total+=read;if(total>Size)throw new IOException("PresentMon download exceeded its size limit.");hash.AppendData(buffer,0,read);await destination.WriteAsync(buffer.AsMemory(0,read),deadline.Token).ConfigureAwait(false);}
                    if(total!=Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(Hash,StringComparison.OrdinalIgnoreCase))throw new IOException("PresentMon download failed size/SHA-256 verification.");
                    complete=true;break;
                }
                if(!complete)throw new IOException("Too many PresentMon download redirects.");
            }
            SensorComponents.AssertProtected(temporary);
            if(File.Exists(FilePath))SensorComponents.AssertProtected(FilePath);
            File.Move(temporary,FilePath,true);
        }
        finally { if(File.Exists(temporary)){SensorComponents.AssertProtected(temporary);File.Delete(temporary);} }
    }
}
