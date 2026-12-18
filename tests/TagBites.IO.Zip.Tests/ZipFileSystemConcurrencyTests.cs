using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemConcurrencyTests : ZipFileSystemTestBase
{
    [Fact]
    public void OpenRead_TwoStreamsFromOneArchive_BothReadable()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        fileSystem.GetFile("report.txt").WriteAllText("first revision");
        fileSystem.GetFile("summary.txt").WriteAllText("second revision");

        using var report = new StreamReader(fileSystem.GetFile("report.txt").OpenRead());
        using var summary = new StreamReader(fileSystem.GetFile("summary.txt").OpenRead());

        Assert.Equal("first revision", report.ReadToEnd());
        Assert.Equal("second revision", summary.ReadToEnd());
    }

    [Fact]
    public void OpenRead_StreamClosedOnAnotherThread_ReleasesTheArchive()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        fileSystem.GetFile("report.txt").WriteAllText("first revision");

        var stream = fileSystem.GetFile("report.txt").OpenRead();
        var closer = new Thread(stream.Dispose);
        closer.Start();
        closer.Join();

        fileSystem.GetFile("summary.txt").WriteAllText("second revision");

        Assert.Equal("second revision", fileSystem.GetFile("summary.txt").ReadAllText());
    }

    [Fact]
    public void WriteAllText_WhileAStreamIsOpen_WaitsForItToClose()
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        fileSystem.GetFile("report.txt").WriteAllText("first revision");

        using var stream = fileSystem.GetFile("report.txt").OpenRead();
        using var writeFinished = new ManualResetEventSlim();
        var writer = new Thread(() =>
        {
            fileSystem.GetFile("summary.txt").WriteAllText("second revision");
            writeFinished.Set();
        });

        writer.Start();
        Assert.False(writeFinished.Wait(TimeSpan.FromMilliseconds(300)));

        stream.Dispose();

        Assert.True(writeFinished.Wait(TimeSpan.FromSeconds(5)));
        writer.Join();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Copy_WithinOneArchive_CopiesTheFileAsync(bool mounted)
    {
        using var fileSystem = ZipFileSystem.Create(ArchivePath);
        fileSystem.GetFile("report.txt").WriteAllText("first revision");

        var virtualDirectory = new VirtualDirectory { Entries = { new VirtualDirectoryEntry(fileSystem.GetDirectory("/"), "archive") } };
        var root = mounted ? virtualDirectory.ToDirectory().GetDirectory("archive") : fileSystem.GetDirectory("/");

        var copy = Task.Run(() => root.GetFile("report.txt").Copy(root.GetFile("2026/report.txt")));
        await copy.WaitAsync(TimeSpan.FromSeconds(10));
        var copyAsync = Task.Run(() => root.GetFile("report.txt").CopyAsync(root.GetFile("2027/report.txt")));
        await copyAsync.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("first revision", fileSystem.GetFile("2026/report.txt").ReadAllText());
        Assert.Equal("first revision", fileSystem.GetFile("2027/report.txt").ReadAllText());
        Assert.True(fileSystem.GetFile("report.txt").Exists);
    }
}
