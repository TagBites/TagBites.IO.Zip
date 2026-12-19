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
}
