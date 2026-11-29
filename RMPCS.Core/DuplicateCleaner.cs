using System.Security.Cryptography;
namespace RMPCS.Core;
public sealed record DuplicateEntry(string Id,string Group,string Path,string KeepPath,long Bytes);
public sealed record DuplicateRemoval(int Deleted,long Bytes,int Skipped,bool Cancelled);
public sealed class DuplicateScan
{
    internal sealed record Snapshot(string Path,string Identity,long Bytes,string Hash);
    private readonly Dictionary<string,(Snapshot File,Snapshot Keep)> approved;
    public string Root {get;}
    public IReadOnlyList<DuplicateEntry> Entries {get;}
    public int Skipped {get;}
    public bool Limited {get;}
    internal DuplicateScan(string root,List<(Snapshot File,Snapshot Keep)> pairs,int skipped,bool limited)
    {
        Root=root;Skipped=skipped;Limited=limited;approved=new();var entries=new List<DuplicateEntry>();
        foreach(var pair in pairs){string id=Guid.NewGuid().ToString("N");approved.Add(id,pair);entries.Add(new(id,pair.File.Hash,pair.File.Path,pair.Keep.Path,pair.File.Bytes));}Entries=entries.AsReadOnly();
    }
    public DuplicateRemoval Remove(IEnumerable<string> ids,CancellationToken cancel)
    {
        int deleted=0,skipped=0;long bytes=0,budget=0;bool cancelled=false;
        foreach(var group in ids.Distinct(StringComparer.Ordinal).Take(2000).Select(id=>approved.TryGetValue(id,out var pair)?pair:default).GroupBy(p=>p.Keep?.Path,StringComparer.OrdinalIgnoreCase))
        {
            if(group.Key is null){skipped+=group.Count();continue;}
            try
            {
                cancel.ThrowIfCancellationRequested();var keep=group.First().Keep;using var keeper=WindowsFile.OpenDuplicate(keep.Path,Root,false,out var key);
                if(key!=keep.Identity||DuplicateCleaner.Hash(keeper,cancel)!=keep.Hash)throw new IOException("The retained copy changed.");
                foreach(var pair in group)
                {
                    cancel.ThrowIfCancellationRequested();
                    try
                    {
                        if(budget+pair.File.Bytes>DuplicateCleaner.MaximumHashBytes){skipped++;continue;}budget+=pair.File.Bytes;
                        using var candidate=WindowsFile.OpenDuplicate(pair.File.Path,Root,true,out var identity);
                        if(identity!=pair.File.Identity||candidate.Length!=keeper.Length||DuplicateCleaner.Hash(candidate,cancel)!=pair.File.Hash||!DuplicateCleaner.Equal(candidate,keeper,cancel)){skipped++;continue;}
                        cancel.ThrowIfCancellationRequested();WindowsFile.RemoveDuplicate(candidate,pair.File.Path,Root,identity);deleted++;bytes+=pair.File.Bytes;approved.Remove(Entries.First(e=>e.Path==pair.File.Path).Id);
                    }
                    catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped++;}
                }
            }
            catch(OperationCanceledException){cancelled=true;break;}
            catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped+=group.Count();}
        }
        return new(deleted,bytes,skipped,cancelled);
    }
}
public static class DuplicateCleaner
{
    public const long MaximumFileBytes=256L*1024*1024,MaximumHashBytes=2L*1024*1024*1024;
    private static readonly HashSet<string> Extensions=new(".jpg .jpeg .png .gif .webp .bmp .tif .tiff .heic .mp3 .wav .flac .aac .m4a .ogg .mp4 .mkv .mov .avi .pdf .txt .csv .docx .xlsx .pptx .odt .ods .zip .7z .rar".Split(' '),StringComparer.OrdinalIgnoreCase);
    public static DuplicateScan Scan(string folder,CancellationToken cancel)
    {
        string root=SafeFileScope.PersonalFolder(folder);var inventory=FileInventory.Scan(root,true,cancel);int skipped=inventory.Skipped;bool limited=inventory.Limited;long budget=0;
        var sizes=new Dictionary<long,List<string>>();
        // Sizes come from the inventory's directory listing; each candidate is reopened and its
        // length re-checked before hashing, and again (with a byte comparison) before any removal.
        foreach(var entry in inventory.Entries??[])
        {
            string path=entry.Path;
            cancel.ThrowIfCancellationRequested();try{if(!Extensions.Contains(Path.GetExtension(path)))continue;long length=entry.Length;if(length<=0||length>MaximumFileBytes){skipped++;continue;}if(!sizes.TryGetValue(length,out var list))sizes[length]=list=[];list.Add(path);}catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped++;}
        }
        var matches=new List<(DuplicateScan.Snapshot File,DuplicateScan.Snapshot Keep)>();var hashes=new Dictionary<string,DuplicateScan.Snapshot>(StringComparer.Ordinal);
        foreach(var size in sizes.Where(s=>s.Value.Count>1).OrderBy(s=>s.Key))foreach(string path in size.Value.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase))
        {
            cancel.ThrowIfCancellationRequested();if(budget+size.Key>MaximumHashBytes||matches.Count>=2000){limited=true;return new(root,matches,skipped,limited);}budget+=size.Key;
            try
            {
                using var file=WindowsFile.OpenDuplicate(path,root,false,out var identity);if(file.Length!=size.Key||file.Length>MaximumFileBytes){skipped++;continue;}string hash=Hash(file,cancel);var row=new DuplicateScan.Snapshot(path,identity,file.Length,hash);string group=file.Length+":"+hash;
                if(hashes.TryGetValue(group,out var keep))matches.Add((row,keep));else hashes[group]=row;
            }
            catch(Exception ex)when(SafeFileScope.FileError(ex)){skipped++;}
        }
        return new(root,matches,skipped,limited);
    }
    internal static string Hash(FileStream file,CancellationToken cancel)
    {
        file.Position=0;using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);byte[] buffer=new byte[65536];int n;while((n=file.Read(buffer))>0){cancel.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);}return Convert.ToHexString(hash.GetHashAndReset());
    }
    internal static bool Equal(FileStream a,FileStream b,CancellationToken cancel)
    {
        a.Position=b.Position=0;byte[] x=new byte[65536],y=new byte[65536];int n;while((n=a.Read(x))>0){cancel.ThrowIfCancellationRequested();int got=0;while(got<n){int part=b.Read(y,got,n-got);if(part==0)return false;got+=part;}if(!x.AsSpan(0,n).SequenceEqual(y.AsSpan(0,n)))return false;}return b.ReadByte()==-1;
    }
}
