using Xunit;

namespace TagBites.IO.Zip.Tests;

public class ZipFileSystemConcurrencyTests : IDisposable
{
    private readonly string _archivePath = Path.Combine(AppContext.BaseDirectory, $"zip-{Guid.NewGuid():N}.zip");

    public void Dispose()
    {
        if (System.IO.File.Exists(_archivePath))
            System.IO.File.Delete(_archivePath);
    }

    [Fact]
    public void OpenRead_TwoStreamsFromOneArchive_BothReadable()
    {
        using var fileSystem = ZipFileSystem.Create(_archivePath);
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
        using var fileSystem = ZipFileSystem.Create(_archivePath);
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
        using var fileSystem = ZipFileSystem.Create(_archivePath);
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
}
