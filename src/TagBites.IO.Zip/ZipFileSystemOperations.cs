using ICSharpCode.SharpZipLib.Zip;
using TagBites.IO.Operations;
using TagBites.IO.Streams;
using TagBites.IO.Zip.Utils;

namespace TagBites.IO.Zip;

internal class ZipFileSystemOperations :
    IFileSystemWriteOperations,
    IFileSystemDirectReadWriteOperations,
    IFileSystemFeatureSupport,
    IDisposable
{
    private readonly ReadWriteLocker _readWriteLocker = new();
    private ZipFile File { get; }

    public string Kind => KnowFileSystemKind.Zip;
    public string Name => File.Name;

    public FileSystemOperationsFeatures Features => FileSystemOperationsFeatures.LastWriteTimeAttributes | FileSystemOperationsFeatures.HierarchicalDirectories | FileSystemOperationsFeatures.RootedPaths;

    public ZipFileSystemOperations(string fullName, string? password = null)
    {
        File = System.IO.File.Exists(fullName)
            ? new ZipFile(fullName)
            : ZipFile.Create(fullName);

        File.Password = password;
    }


    public IFileSystemStructureLinkInfo? GetLinkInfo(string fullName)
    {
        _readWriteLocker.EnterRead();
        try
        {
            return GetInfo(fullName);
        }
        finally
        {
            _readWriteLocker.ExitRead();
        }
    }

    public void ReadFile(FileLink file, Stream stream)
    {
        _readWriteLocker.EnterRead();
        try
        {
            using var entryStream = ReadFileCore(file.FullName);
            entryStream.CopyTo(stream);
        }
        finally
        {
            _readWriteLocker.ExitRead();
        }
    }
    private Stream ReadFileCore(string fullName) => File.GetInputStream(File.GetEntry(PathUtils.ToEntryName(fullName)));
    public IFileLinkInfo WriteFile(FileLink file, Stream stream, bool overwrite)
    {
        if (stream == null)
            throw new ArgumentNullException(nameof(stream));

        _readWriteLocker.EnterWrite();
        try
        {
            WriteFileCore(file.FullName, stream, overwrite);
            return GetFileInfo(file.FullName)!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    private void WriteFileCore(string fullName, Stream stream, bool overwrite)
    {
        var entryName = PathUtils.ToEntryName(fullName);

        if (!overwrite && File.GetEntry(entryName) != null)
            throw new IOException("File already exists.");

        File.BeginUpdate();
        File.Add(new ZipStaticDataSource(stream), entryName, CompressionMethod.Stored);
        File.CommitUpdate();
    }

    public FileAccess GetSupportedDirectAccess(FileLink file) => FileAccess.Read;
    public Stream OpenFileStream(FileLink file, FileAccess access, bool overwrite)
    {
        if (access != FileAccess.Read)
            throw new NotSupportedException();

        _readWriteLocker.EnterRead();
        try
        {
            return new NotifyOnCloseStream(ReadFileCore(file.FullName), _readWriteLocker.ExitRead);
        }
        catch
        {
            _readWriteLocker.ExitRead();
            throw;
        }
    }

    public IFileLinkInfo MoveFile(FileLink source, FileLink destination, bool overwrite)
    {
        _readWriteLocker.EnterWrite();
        try
        {
            var destinationName = PathUtils.ToEntryName(destination.FullName);

            if (!overwrite && File.GetEntry(destinationName) != null)
                throw new IOException("File already exists.");

            var entry = File.GetEntry(PathUtils.ToEntryName(source.FullName));

            File.BeginUpdate();
            File.Add(new ZipEntryDataSource(File, entry), destinationName, CompressionMethod.Stored);
            File.Delete(entry);
            File.CommitUpdate();

            return GetFileInfo(destination.FullName)!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    public void DeleteFile(FileLink file)
    {
        _readWriteLocker.EnterWrite();
        try
        {
            DeleteFileCore(file.FullName);
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    private void DeleteFileCore(string fullName)
    {
        File.BeginUpdate();
        File.Delete(PathUtils.ToEntryName(fullName));
        File.CommitUpdate();
    }

    public IFileSystemStructureLinkInfo CreateDirectory(DirectoryLink directory)
    {
        _readWriteLocker.EnterWrite();
        try
        {
            if (File.GetEntry(PathUtils.GetDirectoryCorrectName(directory.FullName)) == null)
            {
                File.BeginUpdate();
                File.AddDirectory(PathUtils.ToEntryName(directory.FullName));
                File.CommitUpdate();
            }

            return GetDirectoryInfo(directory.FullName)!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    public IFileSystemStructureLinkInfo MoveDirectory(DirectoryLink source, DirectoryLink destination)
    {
        var sourceName = PathUtils.GetDirectoryCorrectName(source.FullName);
        var destinationName = PathUtils.GetDirectoryCorrectName(destination.FullName);

        _readWriteLocker.EnterWrite();
        try
        {
            var entries = GetEntriesUnder(sourceName);

            File.BeginUpdate();
            foreach (var entry in entries)
            {
                var newName = destinationName + entry.Name.Substring(sourceName.Length);

                if (entry.IsDirectory)
                    File.AddDirectory(newName);
                else
                    File.Add(new ZipEntryDataSource(File, entry), newName, CompressionMethod.Stored);
            }
            File.CommitUpdate();

            File.BeginUpdate();
            foreach (var entry in entries)
                File.Delete(entry);
            File.CommitUpdate();

            return GetDirectoryInfo(destination.FullName)!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    public void DeleteDirectory(DirectoryLink directory, bool recursive)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(directory.FullName);

        _readWriteLocker.EnterWrite();
        try
        {
            var entries = GetEntriesUnder(directoryName);

            if (!recursive && entries.Any(x => x.Name != directoryName))
                throw new IOException("Directory is not empty.");

            File.BeginUpdate();
            foreach (var entry in entries)
                File.Delete(entry);
            File.CommitUpdate();
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    public IList<IFileSystemStructureLinkInfo> GetLinks(DirectoryLink directory, FileSystem.ListingOptions options)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(directory.FullName);

        _readWriteLocker.EnterRead();
        try
        {
            var links = new List<IFileSystemStructureLinkInfo>();
            var directoryNames = new HashSet<string>(StringComparer.Ordinal);
            var impliedDirectoryNames = new List<string>();

            foreach (ZipEntry entry in File)
            {
                if (PathUtils.GetChildName(entry.Name, directoryName) is not { Length: > 0 } childName)
                    continue;

                var isDirectChild = entry.Name.Length - directoryName.Length - childName.Length <= 1;
                if (isDirectChild)
                {
                    links.Add(GetInfo(PathUtils.CombineFullName(directory.FullName, childName), entry));

                    if (entry.IsDirectory)
                        directoryNames.Add(childName);
                }
                else
                    impliedDirectoryNames.Add(childName);
            }

            foreach (var childName in impliedDirectoryNames)
                if (directoryNames.Add(childName))
                    links.Add(CreateImpliedDirectoryInfo(PathUtils.CombineFullName(directory.FullName, childName)));

            return links;
        }
        finally
        {
            _readWriteLocker.ExitRead();
        }
    }

    public IFileSystemStructureLinkInfo UpdateMetadata(FileSystemStructureLink link, IFileSystemLinkMetadata metadata)
    {
        var isDirectory = link is DirectoryLink;
        var entryName = isDirectory ? PathUtils.GetDirectoryCorrectName(link.FullName) : PathUtils.ToEntryName(link.FullName);

        _readWriteLocker.EnterWrite();
        try
        {
            if (metadata.LastWriteTime.HasValue && File.GetEntry(entryName) is { } entry)
            {
                entry.DateTime = metadata.LastWriteTime.Value;

                File.BeginUpdate();
                File.Delete(entry);

                if (isDirectory)
                    File.Add(entry);
                else
                    File.Add(new ZipEntryDataSource(File, entry), entry);

                File.CommitUpdate();
            }

            return (isDirectory ? GetDirectoryInfo(link.FullName) : GetFileInfo(link.FullName))!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }

    private ZipLinkInfo? GetFileInfo(string fullName) => GetInfo(fullName) is { IsDirectory: false } info ? info : null;
    private ZipLinkInfo? GetDirectoryInfo(string fullName)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(fullName);
        if (directoryName.Length == 0)
            return CreateImpliedDirectoryInfo(fullName);

        if (File.GetEntry(directoryName) is { IsDirectory: true } entry)
            return GetInfo(fullName, entry);

        return HasEntriesUnder(directoryName)
            ? CreateImpliedDirectoryInfo(fullName)
            : null;
    }
    private ZipLinkInfo? GetInfo(string fullName)
    {
        var entryName = PathUtils.ToEntryName(fullName);
        if (entryName.Length == 0)
            return CreateImpliedDirectoryInfo(fullName);

        return File.GetEntry(entryName) is { } item
            ? GetInfo(fullName, item)
            : GetDirectoryInfo(fullName);
    }
    private ZipLinkInfo CreateImpliedDirectoryInfo(string fullName) => new(this, fullName) { IsDirectory = true };
    private ZipLinkInfo GetInfo(string fullPath, ZipEntry line)
    {
        var item = new ZipLinkInfo(this, fullPath)
        {
            IsDirectory = line.IsDirectory,
            CreationTime = line.DateTime,
            LastWriteTime = line.DateTime,
            Length = line.Size
        };

        return item;
    }

    public void Dispose() => ((IDisposable)File).Dispose();

    private string ComputeMd5(string fullName)
    {
        _readWriteLocker.EnterRead();
        try
        {
            using var stream = ReadFileCore(fullName);
            return HashUtils.Md5(stream);
        }
        finally
        {
            _readWriteLocker.ExitRead();
        }
    }
    private List<ZipEntry> GetEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Where(x => x.Name.StartsWith(directoryName, StringComparison.Ordinal)).ToList();
    private bool HasEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Any(x => x.Name.StartsWith(directoryName, StringComparison.Ordinal));

    private class ZipLinkInfo(ZipFileSystemOperations owner, string fullName) : IFileLinkInfo
    {
        private ZipFileSystemOperations Owner { get; } = owner;

        public string FullName { get; } = fullName;
        public bool Exists => true;
        public bool? IsDirectory { get; set; }

        public DateTime? CreationTime { get; set; }
        public DateTime? LastWriteTime { get; set; }
        public bool IsHidden => false;
        public bool IsReadOnly => false;

        public string ContentPath => FullName;
        public long Length { get; set; }
        public FileHash Hash
        {
            get
            {
                if (!Exists)
                    return FileHash.Empty;

                if (field.IsEmpty)
                    field = new FileHash(FileHashAlgorithm.Md5, Owner.ComputeMd5(FullName));

                return field;
            }
        }
    }
    private class ZipStaticDataSource(Stream stream) : IStaticDataSource
    {
        public Stream GetSource() => stream;
    }
    private class ZipEntryDataSource(ZipFile file, ZipEntry entry) : IStaticDataSource
    {
        public Stream GetSource() => file.GetInputStream(entry);
    }
}
