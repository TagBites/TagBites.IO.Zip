using ICSharpCode.SharpZipLib.Zip;
using TagBites.IO.Operations;
using TagBites.IO.Streams;
using TagBites.IO.Zip.Utils;
using INameTransform = ICSharpCode.SharpZipLib.Core.INameTransform;

namespace TagBites.IO.Zip;

internal class ZipFileSystemOperations :
    IFileSystemWriteOperations,
    IFileSystemDirectReadWriteOperations,
    IFileSystemFeatureSupport,
    IDisposable
{
    private const int UnixTimeExtraField = 0x5455;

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
        File.NameTransform = new EntryNameTransform();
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
    private Stream ReadFileCore(string fullName) => File.GetInputStream(FindEntry(PathUtils.ToEntryName(fullName)));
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
        var entries = FindEntries(entryName);

        if (!overwrite && entries.Count > 0)
            throw new IOException("File already exists.");

        using var bufferedStream = stream.CanSeek ? null : DelayWriteStream.CreateUsingTempFile(stream.CopyTo);

        File.BeginUpdate();
        DeleteEntries(entries);
        File.Add(new ZipStaticDataSource(bufferedStream ?? stream), entryName, CompressionMethod.Stored);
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
            var sourceName = PathUtils.ToEntryName(source.FullName);
            var destinationName = PathUtils.ToEntryName(destination.FullName);
            var replacedEntries = FindEntries(destinationName);

            if (!overwrite && replacedEntries.Count > 0)
                throw new IOException("File already exists.");

            var entry = FindEntry(sourceName) ?? throw new FileNotFoundException("File not found.", source.FullName);

            File.BeginUpdate();
            DeleteEntries(FindEntries(sourceName));
            DeleteEntries(replacedEntries);
            File.Add(new ZipEntryDataSource(File, entry), destinationName, CompressionMethod.Stored);
            AddParentEntry(sourceName, destinationName);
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
        var entryName = PathUtils.ToEntryName(fullName);
        var entries = FindEntries(entryName);
        if (entries.Count == 0)
            return;

        File.BeginUpdate();
        DeleteEntries(entries);
        AddParentEntry(entryName);
        File.CommitUpdate();
    }

    public IFileSystemStructureLinkInfo CreateDirectory(DirectoryLink directory)
    {
        _readWriteLocker.EnterWrite();
        try
        {
            if (FindEntry(PathUtils.GetDirectoryCorrectName(directory.FullName)) == null)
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
            foreach (var entryName in entries.Select(GetEntryName).Distinct())
            {
                var newName = destinationName + entryName.Substring(sourceName.Length);

                if (FindEntry(entryName) is { IsDirectory: false } entry)
                    File.Add(new ZipEntryDataSource(File, entry), newName, CompressionMethod.Stored);
                else
                    File.AddDirectory(newName);
            }
            File.CommitUpdate();

            File.BeginUpdate();
            DeleteEntries(entries);
            AddParentEntry(sourceName);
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

            if (entries.Count == 0)
                return;
            if (!recursive && entries.Any(x => GetEntryName(x) != directoryName))
                throw new IOException("Directory is not empty.");

            File.BeginUpdate();
            DeleteEntries(entries);
            AddParentEntry(directoryName);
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
            var children = new Dictionary<string, (string FullName, ZipEntry? Entry)>(StringComparer.Ordinal);

            foreach (ZipEntry entry in File)
            {
                var entryName = GetEntryName(entry);
                if (PathUtils.GetChildName(entryName, directoryName) is not { Length: > 0 } childName)
                    continue;

                var childFileEntryName = directoryName + childName;
                var childEntryName = entryName == childFileEntryName ? entryName : childFileEntryName + Path.AltDirectorySeparatorChar;
                var childEntry = entryName == childEntryName ? entry : null;

                if (!children.TryGetValue(childEntryName, out var child) || IsBetterMatch(childEntry, child.Entry, entryName))
                    children[childEntryName] = (PathUtils.CombineFullName(directory.FullName, childName), childEntry);
            }

            return children.Values
                .Select(x => (IFileSystemStructureLinkInfo)(x.Entry != null ? GetInfo(x.FullName, x.Entry) : CreateImpliedDirectoryInfo(x.FullName)))
                .ToList();
        }
        finally
        {
            _readWriteLocker.ExitRead();
        }
    }
    private static bool IsBetterMatch(ZipEntry? entry, ZipEntry? current, string entryName) => entry != null && (current == null || current.Name != entryName && entry.Name == entryName);

    public IFileSystemStructureLinkInfo UpdateMetadata(FileSystemStructureLink link, IFileSystemLinkMetadata metadata)
    {
        var isDirectory = link is DirectoryLink;
        var entryName = isDirectory ? PathUtils.GetDirectoryCorrectName(link.FullName) : PathUtils.ToEntryName(link.FullName);

        _readWriteLocker.EnterWrite();
        try
        {
            if (metadata.LastWriteTime is { } lastWriteTime)
                SetLastWriteTimeCore(entryName, isDirectory, lastWriteTime);

            return (isDirectory ? GetDirectoryInfo(link.FullName) : GetFileInfo(link.FullName))!;
        }
        finally
        {
            _readWriteLocker.ExitWrite();
        }
    }
    private void SetLastWriteTimeCore(string entryName, bool isDirectory, DateTime lastWriteTime)
    {
        if (FindEntry(entryName) is not { } entry)
        {
            if (isDirectory && entryName.Length > 0 && HasEntriesUnder(entryName))
            {
                File.BeginUpdate();
                File.Add(new ZipEntry(entryName) { DateTime = lastWriteTime, Size = 0, CompressedSize = 0 });
                File.CommitUpdate();
            }

            return;
        }

        var changedEntry = (ZipEntry)entry.Clone();
        changedEntry.DateTime = lastWriteTime;

        var extraData = new ZipExtraData(changedEntry.ExtraData);
        if (extraData.Delete(UnixTimeExtraField))
            changedEntry.ExtraData = extraData.GetEntryData();

        File.BeginUpdate();
        File.Delete(entry);

        if (isDirectory)
            File.Add(changedEntry);
        else
            File.Add(new ZipEntryDataSource(File, entry), CreateRewrittenEntry(changedEntry));

        File.CommitUpdate();
    }
    private static ZipEntry CreateRewrittenEntry(ZipEntry entry)
    {
        return new ZipEntry(entry.Name)
        {
            DateTime = entry.DateTime,
            Size = entry.Size,
            Crc = entry.Crc,
            CompressionMethod = entry.Size == 0 ? CompressionMethod.Stored : entry.CompressionMethod,
            AESKeySize = entry.AESKeySize,
            IsUnicodeText = entry.IsUnicodeText,
            HostSystem = entry.HostSystem,
            ExternalFileAttributes = entry.ExternalFileAttributes,
            ExtraData = entry.ExtraData,
            Comment = entry.Comment
        };
    }

    private ZipLinkInfo? GetFileInfo(string fullName) => GetInfo(fullName) is { IsDirectory: false } info ? info : null;
    private ZipLinkInfo? GetDirectoryInfo(string fullName)
    {
        var directoryName = PathUtils.GetDirectoryCorrectName(fullName);
        if (directoryName.Length == 0)
            return CreateImpliedDirectoryInfo(fullName);

        if (FindEntry(directoryName) is { IsDirectory: true } entry)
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

        return FindEntry(entryName) is { } item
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
    private ZipEntry? FindEntry(string entryName)
    {
        var index = File.FindEntry(entryName, false);
        return index >= 0
            ? File[index]
            : File.Cast<ZipEntry>().FirstOrDefault(x => GetEntryName(x) == entryName);
    }
    private List<ZipEntry> FindEntries(string entryName) => File.Cast<ZipEntry>().Where(x => GetEntryName(x) == entryName).ToList();
    private List<ZipEntry> GetEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Where(x => IsUnder(x, directoryName)).ToList();
    private bool HasEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Any(x => IsUnder(x, directoryName));
    private static bool IsUnder(ZipEntry entry, string directoryName) => GetEntryName(entry).StartsWith(directoryName, StringComparison.Ordinal);
    private static string GetEntryName(ZipEntry entry)
    {
        var name = PathUtils.NormalizeEntryName(entry.Name);
        return entry.IsDirectory && name.Length > 0 && name[name.Length - 1] != Path.AltDirectorySeparatorChar
            ? name + Path.AltDirectorySeparatorChar
            : name;
    }

    private void DeleteEntries(List<ZipEntry> entries)
    {
        foreach (var entry in entries)
            File.Delete(entry);
    }
    private void AddParentEntry(string removedName, string? addedName = null)
    {
        var parentName = PathUtils.GetParentEntryName(removedName);
        if (parentName.Length == 0 || addedName?.StartsWith(parentName, StringComparison.Ordinal) == true)
            return;

        if (!GetEntriesUnder(parentName).Any(x => !IsRemoved(GetEntryName(x))))
            File.AddDirectory(parentName);

        bool IsRemoved(string name) => name == removedName || removedName[removedName.Length - 1] == Path.AltDirectorySeparatorChar && name.StartsWith(removedName, StringComparison.Ordinal);
    }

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
        public Stream GetSource() => new ZipEntryStream(file.GetInputStream(entry), entry.Size);
    }
    private class ZipEntryStream(Stream stream, long length) : ProxyStream(stream)
    {
        public override long Length => length;
    }
    private class EntryNameTransform : INameTransform
    {
        public string TransformFile(string name) => name;
        public string TransformDirectory(string name) => name.TrimEnd(Path.AltDirectorySeparatorChar) + Path.AltDirectorySeparatorChar;
    }
}
