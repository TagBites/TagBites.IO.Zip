using System.IO.Compression;
using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemEntryContentTests : ZipFileSystemTestBase
{
    [Fact]
    public void CompressedEntries_AreMovedWithTheirContent()
    {
        var content = string.Join(' ', Enumerable.Repeat("summary", 500));
        CreateArchive(("lib/net8.0/summary.txt", content), ("notes.txt", content), ("docs\\guide.txt", content), ("docs\\2026\\guide.txt", "old"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        fileSystem.GetDirectory("lib").Move(fileSystem.GetDirectory("bin"));
        fileSystem.GetFile("notes.txt").Move(fileSystem.GetFile("bin/notes.txt"));
        fileSystem.GetFile("docs/guide.txt").Move(fileSystem.GetFile("docs/2026/guide.txt"), true);
        fileSystem.GetFile("bin/notes.txt").UpdateMetadata(new FileSystemLinkMetadata { LastWriteTime = new DateTime(2026, 3, 14, 9, 30, 0) });

        Assert.Equal(["bin/net8.0/summary.txt=" + content, "bin/notes.txt=" + content, "docs/2026/guide.txt=" + content], GetContent(fileSystem));
        Assert.Equal(new DateTime(2026, 3, 14, 9, 30, 0), fileSystem.GetFile("bin/notes.txt").ModifyTime);
    }

    [Fact]
    public async Task Write_StreamWithoutLength_WritesTheContentAsync()
    {
        CreateArchive(("summary.txt", "summary"));
        var targetPath = ArchivePath + ".copy";

        try
        {
            using var source = ZipFileSystem.Create(ArchivePath);
            using var target = ZipFileSystem.Create(targetPath);

            source.GetFile("summary.txt").Copy(target.GetFile("summary.txt"));
            await source.GetFile("summary.txt").CopyAsync(target.GetFile("2026/summary.txt"));

            Assert.Equal(["2026/summary.txt=summary", "summary.txt=summary"], GetContent(target));
        }
        finally
        {
            System.IO.File.Delete(targetPath);
        }
    }

    [Theory]
    [InlineData(CompressionLevel.Optimal, 20)]
    [InlineData(CompressionLevel.Fastest, 20)]
    [InlineData(CompressionLevel.NoCompression, 20)]
    [InlineData(CompressionLevel.Optimal, 45)]
    [InlineData(CompressionLevel.NoCompression, 45)]
    [InlineData(CompressionLevel.NoCompression, 0)]
    public void UpdateMetadata_FileOfAnotherTool_KeepsTheContent(CompressionLevel level, byte version)
    {
        var content = string.Concat(Enumerable.Range(0, 5000).Select(x => $"order {x} net {x * 37 % 1000}\n"));
        using (var archive = ZipFile.Open(ArchivePath, ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(archive.CreateEntry("orders.txt", level).Open());
            writer.Write(content);
        }

        var bytes = System.IO.File.ReadAllBytes(ArchivePath);
        bytes[4] = version;
        bytes[bytes.AsSpan().LastIndexOf("PK\u0001\u0002"u8) + 6] = version;
        System.IO.File.WriteAllBytes(ArchivePath, bytes);

        var lastWriteTime = new DateTime(2026, 3, 14, 9, 30, 0);
        using (var fileSystem = ZipFileSystem.Create(ArchivePath))
        {
            fileSystem.GetFile("orders.txt").UpdateMetadata(new FileSystemLinkMetadata { LastWriteTime = lastWriteTime });
            Assert.Equal(content, fileSystem.GetFile("orders.txt").ReadAllText());
        }

        using (var archive = new ICSharpCode.SharpZipLib.Zip.ZipFile(ArchivePath))
            Assert.True(archive.TestArchive(true));

        using var reopened = ZipFileSystem.Create(ArchivePath);
        Assert.Equal(lastWriteTime, reopened.GetFile("orders.txt").ModifyTime);
        Assert.Equal(content, reopened.GetFile("orders.txt").ReadAllText());
    }

    [Fact]
    public void UpdateMetadata_EntryWithUnixTime_ChangesTheLastWriteTime()
    {
        byte[] unixTime = [0x55, 0x54, 5, 0, 1, .. BitConverter.GetBytes((int)new DateTimeOffset(2019, 3, 3, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds())];
        using (var output = new ICSharpCode.SharpZipLib.Zip.ZipOutputStream(System.IO.File.Create(ArchivePath)))
        {
            output.PutNextEntry(new ICSharpCode.SharpZipLib.Zip.ZipEntry("notes.txt") { ExtraData = unixTime });
            output.Write("notes"u8);
            output.CloseEntry();
        }

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        Assert.Equal(2019, fileSystem.GetFile("notes.txt").ModifyTime!.Value.Year);
        var lastWriteTime = new DateTime(2026, 3, 14, 9, 30, 0);

        fileSystem.GetFile("notes.txt").UpdateMetadata(new FileSystemLinkMetadata { LastWriteTime = lastWriteTime });

        Assert.Equal(lastWriteTime, fileSystem.GetFile("notes.txt").ModifyTime);
        Assert.Equal(["notes.txt=notes"], GetContent(fileSystem));
    }
}
