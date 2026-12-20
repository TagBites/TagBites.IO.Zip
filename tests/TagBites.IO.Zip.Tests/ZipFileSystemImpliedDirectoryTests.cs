using ICSharpCode.SharpZipLib.Zip;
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

    [Fact]
    public void DirectoryWithoutEntry_StaysAfterItsLastFileIsRemoved()
    {
        CreateArchive(("lib/notes.txt", "notes"), ("docs/notes.txt", "notes"), ("src/2026/notes.txt", "notes"), ("bin/2026/notes.txt", "notes"), ("summary.txt", "summary"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        fileSystem.GetFile("lib/notes.txt").Delete();
        fileSystem.GetFile("docs/notes.txt").Move(fileSystem.GetFile("notes.txt"));
        fileSystem.GetDirectory("src/2026").Delete(true);
        fileSystem.GetDirectory("bin/2026").Move(fileSystem.GetDirectory("2026"));

        Assert.Equal(["/2026", "/bin", "/docs", "/lib", "/src"], fileSystem.GetDirectory("/").GetDirectories().Select(x => x.FullName).Order());
        Assert.Equal(["2026/notes.txt=notes", "notes.txt=notes", "summary.txt=summary"], GetContent(fileSystem));
    }

    [Fact]
    public void UpdateMetadata_DirectoryWithoutEntry_ChangesTheLastWriteTime()
    {
        CreateArchive(("lib/notes.txt", "notes"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var lastWriteTime = new DateTime(2026, 3, 14, 9, 30, 0);

        fileSystem.GetDirectory("lib").UpdateMetadata(new FileSystemLinkMetadata { LastWriteTime = lastWriteTime });

        Assert.Equal(lastWriteTime, fileSystem.GetDirectory("lib").ModifyTime);
        Assert.Equal(["lib/notes.txt=notes"], GetContent(fileSystem));
    }

    [Fact]
    public void Delete_LinksOfDeletedParent_RestoresNoDirectory()
    {
        CreateArchive(("docs/notes.txt", "notes"), ("docs/2026/january.txt", "january"), ("summary.txt", "summary"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        foreach (var link in fileSystem.GetDirectory("/").GetLinks(recursive: true).OrderBy(x => x.FullName.Length))
        {
            if (link is DirectoryLink directory)
                directory.Delete(true);
            else
                link.Delete();
        }

        Assert.Empty(fileSystem.GetDirectory("/").GetLinks(recursive: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectoryMarkedOnlyWithAnAttribute_IsOneDirectory(bool entryAfterFile)
    {
        // The default name transform adds a trailing slash
        using (var output = new ZipOutputStream(System.IO.File.Create(ArchivePath)) { NameTransform = null })
        {
            if (entryAfterFile)
                WriteFile(output);
            output.PutNextEntry(new ZipEntry("docs") { ExternalFileAttributes = (int)FileAttributes.Directory });
            if (!entryAfterFile)
                WriteFile(output);
        }

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        Assert.Equal(["/docs", "/docs/notes.txt"], fileSystem.GetDirectory("/").GetLinks(recursive: true).Select(x => x.FullName).Order());

        var copy = MemoryFileSystem.CreateMemory().GetDirectory("/copy");
        fileSystem.GetDirectory("/").Copy(copy);
        Assert.Equal("notes", copy.GetFile("docs/notes.txt").ReadAllText());

        fileSystem.GetDirectory("docs").Delete(true);
        Assert.Empty(fileSystem.GetDirectory("/").GetLinks());
        Assert.False(fileSystem.GetDirectory("docs").Exists);

        static void WriteFile(ZipOutputStream output)
        {
            output.PutNextEntry(new ZipEntry("docs/notes.txt"));
            output.Write("notes"u8);
        }
    }
}
