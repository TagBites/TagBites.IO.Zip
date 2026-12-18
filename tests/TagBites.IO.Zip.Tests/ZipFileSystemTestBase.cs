using System.IO.Compression;

namespace TagBites.IO.Zip.Tests;

public abstract class ZipFileSystemTestBase : IDisposable
{
    protected string ArchivePath { get; } = Path.Combine(AppContext.BaseDirectory, $"zip-{Guid.NewGuid():N}.zip");


    public void Dispose()
    {
        if (System.IO.File.Exists(ArchivePath))
            System.IO.File.Delete(ArchivePath);
    }

    protected void CreateArchive(params string[] entryNames)
    {
        using var archive = ZipFile.Open(ArchivePath, ZipArchiveMode.Create);
        foreach (var entryName in entryNames)
            archive.CreateEntry(entryName);
    }
}
