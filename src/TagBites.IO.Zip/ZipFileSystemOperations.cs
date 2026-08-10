using System.Security.Cryptography;
using System.Text;
using ICSharpCode.SharpZipLib.Zip;
using TagBites.IO.Operations;
using TagBites.IO.Streams;

namespace TagBites.IO.Zip;

internal class ZipFileSystemOperations :
    IFileSystemWriteOperations,
    IFileSystemDirectReadWriteOperations,
    IFileSystemFeatureSupport,
    IDisposable
{
    private readonly Locker _locker = new();
    private ZipFile File { get; }

    public string Kind => KnowFileSystemKind.Zip;
    public string Name => File.Name;

    public FileSystemOperationsFeatures Features => FileSystemOperationsFeatures.LastWriteTimeAttributes | FileSystemOperationsFeatures.HierarchicalDirectories;

    public ZipFileSystemOperations(string fullName, string? password = null)
    {
        File = System.IO.File.Exists(fullName)
            ? new ZipFile(fullName)
            : ZipFile.Create(fullName);

        File.Password = password;
    }


    public IFileSystemStructureLinkInfo? GetLinkInfo(string fullName)
    {
        _locker.EnterRead();
        try
        {
            return GetInfo(fullName);
        }
        finally
        {
            _locker.ExitRead();
        }
    }

    public void ReadFile(FileLink file, Stream stream)
    {
        _locker.EnterRead();
        try
        {
            using var entryStream = ReadFileCore(file.FullName);
            entryStream.CopyTo(stream);
        }
        finally
        {
            _locker.ExitRead();
        }
    }
    private Stream ReadFileCore(string fullName) => File.GetInputStream(File.GetEntry(PathUtils.ToEntryName(fullName)));
    public IFileLinkInfo WriteFile(FileLink file, Stream stream, bool overwrite)
    {
        if (stream == null)
            throw new ArgumentNullException(nameof(stream));

        _locker.EnterWrite();
        try
        {
            WriteFileCore(file.FullName, stream, overwrite);
            return GetFileInfo(file.FullName)!;
        }
        finally
        {
            _locker.ExitWrite();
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

        _locker.EnterRead();
        try
        {
            return new NotifyOnCloseStream(ReadFileCore(file.FullName), _locker.ExitRead);
        }
        catch
        {
            _locker.ExitRead();
            throw;
        }
    }

    public IFileLinkInfo MoveFile(FileLink source, FileLink destination, bool overwrite)
    {
        _locker.EnterWrite();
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
            _locker.ExitWrite();
        }
    }
    public void DeleteFile(FileLink file)
    {
        _locker.EnterWrite();
        try
        {
            DeleteFileCore(file.FullName);
        }
        finally
        {
            _locker.ExitWrite();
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
        _locker.EnterWrite();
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
            _locker.ExitWrite();
        }
    }
    public IFileSystemStructureLinkInfo MoveDirectory(DirectoryLink source, DirectoryLink destination)
    {
        var sourceName = PathUtils.GetDirectoryCorrectName(source.FullName);
        var destinationName = PathUtils.GetDirectoryCorrectName(destination.FullName);

        _locker.EnterWrite();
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
            _locker.ExitWrite();
        }
    }
    public void DeleteDirectory(DirectoryLink directory, bool recursive)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(directory.FullName);

        _locker.EnterWrite();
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
            _locker.ExitWrite();
        }
    }
    public IList<IFileSystemStructureLinkInfo> GetLinks(DirectoryLink directory, FileSystem.ListingOptions options)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(directory.FullName);

        _locker.EnterRead();
        try
        {
            return File.Cast<ZipEntry>()
                .Where(x => PathUtils.IsDirectChild(x.Name, directoryName))
                .Select(x => GetInfo(PathUtils.CombineFullName(directory.FullName, x.Name.Substring(directoryName.Length)), x))
                .Cast<IFileSystemStructureLinkInfo>()
                .ToList();
        }
        finally
        {
            _locker.ExitRead();
        }
    }

    public IFileSystemStructureLinkInfo UpdateMetadata(FileSystemStructureLink link, IFileSystemLinkMetadata metadata)
    {
        var isDirectory = link is DirectoryLink;
        var entryName = isDirectory ? PathUtils.GetDirectoryCorrectName(link.FullName) : PathUtils.ToEntryName(link.FullName);

        _locker.EnterWrite();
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
            _locker.ExitWrite();
        }
    }

    private ZipLinkInfo? GetFileInfo(string fullName) => GetInfo(fullName) is { IsDirectory: false } info ? info : null;
    private ZipLinkInfo? GetDirectoryInfo(string fullName)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(fullName);

        return directoryName.Length == 0
            ? CreateRootInfo(fullName)
            : GetInfo(directoryName) is { IsDirectory: true } info ? info : null;
    }
    private ZipLinkInfo? GetInfo(string fullName)
    {
        var entryName = PathUtils.ToEntryName(fullName);
        if (entryName.Length == 0)
            return CreateRootInfo(fullName);

        if (File.GetEntry(entryName) is { } item)
            return GetInfo(fullName, item);

        return File.GetEntry(PathUtils.GetDirectoryCorrectName(fullName)) is { } directory
            ? GetInfo(fullName, directory)
            : null;
    }
    private ZipLinkInfo CreateRootInfo(string fullName) => new(this, fullName) { IsDirectory = true };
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
        _locker.EnterRead();
        try
        {
            using var stream = ReadFileCore(fullName);
            return HashHelper.Md5(stream);
        }
        finally
        {
            _locker.ExitRead();
        }
    }
    private List<ZipEntry> GetEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Where(x => x.Name.StartsWith(directoryName, StringComparison.Ordinal)).ToList();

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
    private static class HashHelper
    {
        internal static string Md5(Stream stream)
        {
            using var algorithm = MD5.Create();
            var hash = algorithm.ComputeHash(stream);
            return HashBytesToString(hash);
        }

        private static string HashBytesToString(byte[] hash)
        {
            var sb = new StringBuilder(hash.Length * 2);

            foreach (var value in hash)
                sb.Append(value.ToString("x2"));

            return sb.ToString();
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
