using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemImpliedDirectoryTests : ZipFileSystemTestBase
{
    [Fact]
    public void GetFiles_ArchiveWithoutDirectoryEntries_ListsEveryFile()
    {
        CreateArchive("README.md", "lib/net5.0/TagBites.IO.dll", "lib/netstandard2.0/TagBites.IO.dll");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var root = fileSystem.GetDirectory("/");

        Assert.Single(root.GetFiles("*", false));
        Assert.Equal(2, root.GetFiles("*.dll", true).Count);
        Assert.Equal(2, fileSystem.GetDirectory("lib").GetFiles("*.dll", true).Count);
    }

    [Fact]
    public void Exists_DirectoryWithoutEntry_IsTrue()
    {
        CreateArchive("lib/net5.0/TagBites.IO.dll");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.True(fileSystem.GetDirectory("lib").Exists);
        Assert.True(fileSystem.GetDirectory("lib/net5.0").Exists);
        Assert.False(fileSystem.GetDirectory("li").Exists);
    }

    [Fact]
    public void GetDirectories_ArchiveWithAndWithoutDirectoryEntries_ListsEachDirectoryOnce()
    {
        CreateArchive("docs/", "docs/guide.md", "lib/net5.0/TagBites.IO.dll", "lib/netstandard2.0/TagBites.IO.dll");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var names = fileSystem.GetDirectory("/").GetDirectories().Select(x => x.Name).Order().ToList();

        Assert.Equal(["docs", "lib"], names);
    }

    [Fact]
    public void Move_DirectoryWithoutEntry_MovesEveryFile()
    {
        CreateArchive("lib/net5.0/TagBites.IO.dll");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        fileSystem.GetDirectory("lib").Move(fileSystem.GetDirectory("bin"));

        Assert.False(fileSystem.GetDirectory("lib").Exists);
        Assert.True(fileSystem.GetFile("bin/net5.0/TagBites.IO.dll").Exists);
    }
}
