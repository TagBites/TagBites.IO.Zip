using System.IO.Compression;

namespace TagBites.IO.Zip.Tests;

public abstract class ZipFileSystemTestBase : IDisposable
{
    private const string RootDirectory = "/";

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
    protected void CreateArchive(params (string Name, string Content)[] entries)
    {
        using var archive = ZipFile.Open(ArchivePath, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());
            writer.Write(content);
        }
    }
    protected static string[] GetContent(FileSystem fileSystem)
    {
        return fileSystem.GetDirectory(RootDirectory).GetFiles("*", true)
            .Select(x => $"{x.FullName[1..]}={x.ReadAllText()}")
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
