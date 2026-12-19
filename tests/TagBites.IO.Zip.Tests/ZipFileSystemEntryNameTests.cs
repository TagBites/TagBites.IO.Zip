using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemEntryNameTests : ZipFileSystemTestBase
{
    [Fact]
    public void NamesInAnotherLetterCase_AreSeparateEntries()
    {
        CreateArchive(("a.txt", "lower"), ("A.txt", "upper"), ("Docs/x.txt", "upper"), ("docs/x.txt", "lower"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.Equal("upper", fileSystem.GetFile("A.txt").ReadAllText());
        Assert.Equal("upper", fileSystem.GetFile("Docs/x.txt").ReadAllText());

        fileSystem.GetFile("A.txt").Delete();
        Assert.Equal(["Docs/x.txt=upper", "a.txt=lower", "docs/x.txt=lower"], GetContent(fileSystem));
        Assert.False(fileSystem.GetFile("A.txt").Exists);

        fileSystem.GetFile("docs/x.txt").Move(fileSystem.GetFile("Docs/x.txt"), true);
        Assert.Equal(["Docs/x.txt=lower", "a.txt=lower"], GetContent(fileSystem));
    }

    [Theory]
    [InlineData("report:1.txt")]
    [InlineData("report*1.txt")]
    [InlineData("report?1.txt")]
    [InlineData("report|1.txt")]
    public void CharacterThatWindowsRejects_IsKept(string name)
    {
        CreateArchive(("report_1.txt", "other"), ("summary.txt", "summary"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        fileSystem.GetFile(name).WriteAllText("report");
        fileSystem.GetFile("summary.txt").Move(fileSystem.GetFile("archive/" + name));
        fileSystem.GetDirectory("archive").Move(fileSystem.GetDirectory("2026:08"));
        fileSystem.GetDirectory("drafts:" + name).Create();

        Assert.Equal(new[] { "2026:08/" + name + "=summary", name + "=report", "report_1.txt=other" }.Order(StringComparer.Ordinal), GetContent(fileSystem));
        Assert.True(fileSystem.GetDirectory("drafts:" + name).Exists);
    }

    [Theory]
    [InlineData("docs/notes.txt", "docs\\notes.txt")]
    [InlineData("docs\\notes.txt", "docs/notes.txt")]
    [InlineData("docs/notes.txt", "./docs/notes.txt")]
    public void TwoEntriesWithOnePath_AreOneFile(string firstName, string secondName)
    {
        CreateArchive((firstName, firstName), (secondName, secondName));
        using (var fileSystem = ZipFileSystem.Create(ArchivePath))
        {
            Assert.Equal(["docs/notes.txt=docs/notes.txt"], GetContent(fileSystem));

            fileSystem.GetDirectory("docs").Move(fileSystem.GetDirectory("manual"));
            Assert.Equal(["manual/notes.txt=docs/notes.txt"], GetContent(fileSystem));
        }

        System.IO.File.Delete(ArchivePath);
        CreateArchive((firstName, firstName), (secondName, secondName));
        using (var fileSystem = ZipFileSystem.Create(ArchivePath))
        {
            fileSystem.GetFile("docs/notes.txt").Delete();
            Assert.Empty(GetContent(fileSystem));
        }
    }

    [Theory]
    [InlineData("./notes.txt", "/notes.txt")]
    [InlineData("./docs/notes.txt", "/docs/notes.txt")]
    [InlineData("/docs/notes.txt", "/docs/notes.txt")]
    [InlineData("docs//notes.txt", "/docs/notes.txt")]
    [InlineData(".. /notes.txt", "/.. /notes.txt")]
    [InlineData(".../notes.txt", "/.../notes.txt")]
    public void EntryName_IsReadAsAPath(string entryName, string fullName)
    {
        CreateArchive((entryName, "notes"));
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.Equal([fullName], fileSystem.GetDirectory("/").GetFiles("*", true).Select(x => x.FullName));

        var file = fileSystem.GetFile(fullName);
        Assert.Equal("notes", file.ReadAllText());
        file.WriteAllText("changed");
        Assert.Equal([fullName[1..] + "=changed"], GetContent(fileSystem));
    }

    [Theory]
    [InlineData("../up.txt")]
    [InlineData("../")]
    [InlineData("..")]
    public void GetLinks_ParentSegmentEntry_IsNotListed(string entryName)
    {
        CreateArchive(entryName, "README.md", "docs/guide.md", "docs/" + entryName);

        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.Equal(["/README.md", "/docs"], fileSystem.GetDirectory("/").GetLinks().Select(x => x.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(["/docs/guide.md"], fileSystem.GetDirectory("docs").GetLinks().Select(x => x.FullName));
    }

    [Fact]
    public void CopyTo_ParentSegmentEntry_LeavesTheParentOfTheTargetUntouched()
    {
        CreateArchive("../up.txt", "README.md");
        var parent = FileSystem.Local.GetDirectory(Path.Combine(AppContext.BaseDirectory, $"zip-{Guid.NewGuid():N}"));
        parent.GetFile("notes.txt").WriteAllText("notes");
        var target = parent.GetDirectory("target");
        target.Create();

        try
        {
            using var fileSystem = ZipFileSystem.Create(ArchivePath);
            foreach (var link in fileSystem.GetDirectory("/").GetLinks())
                link.CopyTo(target, true);

            Assert.Equal(["notes.txt", "target"], parent.GetLinks().Select(x => x.Name).Order());
            Assert.Equal(["README.md"], target.GetLinks().Select(x => x.Name));
        }
        finally
        {
            parent.Delete(true);
        }
    }

    [Theory]
    [InlineData("C:/report.txt", "/C:")]
    [InlineData("2026-08-03T14:00/report.txt", "/2026-08-03T14:00")]
    [InlineData("docs\\report.txt", "/docs")]
    public void GetLinks_ColonOrBackslashInEntryName_ListsEveryLevel(string entryName, string directoryName)
    {
        CreateArchive(entryName, "README.md");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var root = fileSystem.GetDirectory("/");
        var fileName = directoryName + "/report.txt";

        Assert.Equal([directoryName], root.GetDirectories().Select(x => x.FullName));
        Assert.Equal(["/README.md"], root.GetFiles().Select(x => x.FullName));
        Assert.Equal([fileName], fileSystem.GetDirectory(directoryName).GetLinks().Select(x => x.FullName));
        Assert.Equal(["/README.md", fileName], root.GetFiles("*", true).Select(x => x.FullName));
        Assert.True(fileSystem.GetFile(fileName).Exists);
    }

    [Fact]
    public void BackslashInEntryName_IsADirectorySeparator()
    {
        CreateArchive("docs\\", "docs\\guides\\setup.md", "docs/guides\\intro.md");

        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        var setup = fileSystem.GetFile("docs/guides/setup.md");

        setup.WriteAllText("first revision");
        Assert.Equal("first revision", setup.ReadAllText());
        Assert.Equal(["intro.md", "setup.md"], fileSystem.GetDirectory("docs/guides").GetFiles().Select(x => x.Name).Order());

        fileSystem.GetDirectory("docs").Move(fileSystem.GetDirectory("manual"));
        Assert.Equal(["/manual/guides/intro.md", "/manual/guides/setup.md"], fileSystem.GetDirectory("/").GetFiles("*", true).Select(x => x.FullName).Order());
        Assert.False(fileSystem.GetDirectory("docs").Exists);

        fileSystem.GetFile("manual/guides/intro.md").Delete();
        fileSystem.GetDirectory("manual").Delete(true);
        Assert.Empty(fileSystem.GetDirectory("/").GetLinks());
    }
}
