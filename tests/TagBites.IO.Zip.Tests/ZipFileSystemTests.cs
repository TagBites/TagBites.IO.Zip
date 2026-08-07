using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemTests : IDisposable
{
    private readonly string _archivePath = Path.Combine(AppContext.BaseDirectory, $"zip-{Guid.NewGuid():N}.zip");

    public void Dispose()
    {
        if (System.IO.File.Exists(_archivePath))
            System.IO.File.Delete(_archivePath);
    }

    [Fact]
    public void Create_NewArchive_KindIsZip()
    {
        using var fileSystem = ZipFileSystem.Create(_archivePath);

        Assert.Equal(KnowFileSystemKind.Zip, fileSystem.Kind);
    }

    [Fact]
    public void Create_NewArchive_NameIsArchivePath()
    {
        using var fileSystem = ZipFileSystem.Create(_archivePath);

        Assert.Equal(_archivePath, fileSystem.Name);
    }

    [Fact]
    public void Create_NonExistingPath_CreatesTheArchive()
    {
        Assert.False(System.IO.File.Exists(_archivePath));

        using var fileSystem = ZipFileSystem.Create(_archivePath);

        Assert.True(System.IO.File.Exists(_archivePath));
    }

    [Fact]
    public void Create_ExistingArchive_OpensItInsteadOfReplacing()
    {
        using (var fileSystem = ZipFileSystem.Create(_archivePath))
            fileSystem.GetFile("file.txt").WriteAllText("content");

        using var reopened = ZipFileSystem.Create(_archivePath);

        Assert.True(reopened.GetFile("file.txt").Exists);
    }

    [Fact]
    public void Create_WithPassword_IsAccepted()
    {
        using var fileSystem = ZipFileSystem.Create(_archivePath, "secret");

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
        using var fileSystem = ZipFileSystem.Create(_archivePath);

        Assert.True(fileSystem.Features.HasFlag(FileSystemFeatures.WriteOperations));
        Assert.True(fileSystem.Features.HasFlag(FileSystemFeatures.LastWriteTimeAttributes));
        Assert.False(fileSystem.Features.HasFlag(FileSystemFeatures.HiddenAttribute));
        Assert.False(fileSystem.Features.HasFlag(FileSystemFeatures.ReadOnlyAttribute));
    }
}
