using System.IO.Compression;
using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemRootTests : ZipFileSystemTestBase
{
    [Fact]
    public void OpenWrite_ThroughTheRootLinkWithMissingDirectory_WritesTheFile()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var root = fileSystem.GetDirectory("/");

        using (var stream = root.GetFile("guide/second.md").OpenWrite())
            stream.Write("# Second"u8);

        Assert.Equal("# Second", fileSystem.GetFile("guide/second.md").ReadAllText());
    }

    [Fact]
    public void WriteAllText_ThroughTheRootLinkWithNestedMissingDirectories_CreatesEveryDirectory()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var root = fileSystem.GetDirectory("/");

        root.GetFile("reports/2026/summary.md").WriteAllText("# Summary");

        Assert.True(fileSystem.GetDirectory("reports").Exists);
        Assert.True(fileSystem.GetDirectory("reports/2026").Exists);
        Assert.Equal("# Summary", fileSystem.GetFile("reports/2026/summary.md").ReadAllText());
    }

    [Fact]
    public void Create_ThroughTheRootLink_CreatesTheDirectory()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        fileSystem.GetDirectory("/").GetDirectory("guide").Create();

        Assert.True(fileSystem.GetDirectory("guide").Exists);
    }

    [Fact]
    public void Move_ThroughTheRootLink_MovesTheDirectory()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var root = fileSystem.GetDirectory("/");
        fileSystem.GetFile("guide/second.md").WriteAllText("# Second");

        root.GetDirectory("guide").Move(root.GetDirectory("manual"));

        Assert.False(fileSystem.GetDirectory("guide").Exists);
        Assert.Equal("# Second", fileSystem.GetFile("manual/second.md").ReadAllText());
    }

    [Fact]
    public void UpdateMetadata_ThroughTheRootLink_ChangesTheLastWriteTime()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        fileSystem.GetDirectory("guide").Create();
        var lastWriteTime = new DateTime(2026, 3, 14, 9, 30, 0);

        fileSystem.GetDirectory("/").GetDirectory("guide").UpdateMetadata(new FileSystemLinkMetadata { LastWriteTime = lastWriteTime });

        Assert.Equal(lastWriteTime, fileSystem.GetDirectory("guide").ModifyTime);
    }

    [Fact]
    public void WriteAllText_ThroughTheRootLink_ArchiveIsReadableByZipFile()
    {
        using (var fileSystem = ZipFileSystem.Create(ArchivePath))
        {
            var root = fileSystem.GetDirectory("/");
            root.GetFile("README.md").WriteAllText("# Guide");
            root.GetFile("guide/second.md").WriteAllText("# Second");
        }

        using var archive = ZipFile.OpenRead(ArchivePath);
        var names = archive.Entries.Select(x => x.FullName).ToList();

        Assert.DoesNotContain(names, x => x.Length == 0 || x.StartsWith('/'));
        Assert.Equal("# Guide", ReadEntry(archive, "README.md"));
        Assert.Equal("# Second", ReadEntry(archive, "guide/second.md"));
    }

    private static string ReadEntry(ZipArchive archive, string entryName)
    {
        using var reader = new StreamReader(archive.GetEntry(entryName)!.Open());
        return reader.ReadToEnd();
    }
}
