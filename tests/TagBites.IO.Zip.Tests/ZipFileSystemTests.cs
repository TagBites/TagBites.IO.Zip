using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemTests : ZipFileSystemTestBase
{
    [Fact]
    public void Create_NewArchive_KindIsZip()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.Equal(KnowFileSystemKind.Zip, fileSystem.Kind);
    }

    [Fact]
    public void Create_NewArchive_NameIsArchivePath()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.Equal(ArchivePath, fileSystem.Name);
    }

    [Fact]
    public void Create_NonExistingPath_CreatesTheArchive()
    {
        Assert.False(System.IO.File.Exists(ArchivePath));

        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.True(System.IO.File.Exists(ArchivePath));
    }

    [Fact]
    public void Create_ExistingArchive_OpensItInsteadOfReplacing()
    {
        using (var fileSystem = ZipFileSystem.Create(ArchivePath))
            fileSystem.GetFile("file.txt").WriteAllText("content");

        using var reopened = ZipFileSystem.Create(ArchivePath);

        Assert.True(reopened.GetFile("file.txt").Exists);
    }

    [Fact]
    public void Create_WithPassword_IsAccepted()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath, "secret");

        Assert.Equal(KnowFileSystemKind.Zip, fileSystem.Kind);
    }

    [Fact]
    public void Create_NullPath_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => ZipFileSystem.Create(null!));
    }

    [Fact]
    public void Create_ReportsWriteSupport()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.True(fileSystem.Features.HasFlag(FileSystemFeatures.WriteOperations));
        Assert.True(fileSystem.Features.HasFlag(FileSystemFeatures.LastWriteTimeAttributes));
        Assert.False(fileSystem.Features.HasFlag(FileSystemFeatures.HiddenAttribute));
        Assert.False(fileSystem.Features.HasFlag(FileSystemFeatures.ReadOnlyAttribute));
    }

    [Fact]
    public void Create_ReportsRootedPaths()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);

        Assert.True(fileSystem.Features.HasFlag(FileSystemFeatures.RootedPaths));
    }
}
