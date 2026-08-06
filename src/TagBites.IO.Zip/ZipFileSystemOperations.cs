using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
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


    public IFileSystemStructureLinkInfo? GetLinkInfo(string fullName) => GetInfo(fullName);

    public void ReadFile(FileLink file, Stream stream)
    {
        lock (File)
        {
            using var entryStream = ReadFile(file.FullName);
            entryStream.CopyTo(stream);
        }
    }
    private Stream ReadFile(string fullName) => File.GetInputStream(File.GetEntry(fullName));
    public IFileLinkInfo WriteFile(FileLink file, Stream stream, bool overwrite)
    {
        if (stream == null)
            throw new ArgumentNullException(nameof(stream));

        if (!overwrite && File.GetEntry(file.FullName) != null)
            throw new IOException("File already exists.");

        lock (File)
        {
            File.BeginUpdate();
            File.Add(new ZipStaticDataSource(stream), file.FullName, CompressionMethod.Stored);
            File.CommitUpdate();
        }

        return GetFileInfo(file.FullName)!;
    }

    public FileAccess GetSupportedDirectAccess(FileLink file) => FileAccess.Read;
    public Stream OpenFileStream(FileLink file, FileAccess access, bool overwrite)
    {
        if (access != FileAccess.Read)
            throw new NotSupportedException();

        Monitor.Enter(File);
        try
        {
            var stream = ReadFile(file.FullName);

            return new NotifyOnCloseStream(stream, () => Monitor.Exit(File));
        }
        catch
        {
            Monitor.Exit(File);
            throw;
        }
    }

    public IFileLinkInfo MoveFile(FileLink source, FileLink destination, bool overwrite)
    {
        lock (File)
        {
            var stream = ReadFile(source.FullName);
            WriteFile(destination, stream, overwrite);
            DeleteFile(source);
        }

        return GetFileInfo(destination.FullName)!;
    }
    public void DeleteFile(FileLink file)
    {
        lock (File)
        {
            File.BeginUpdate();
            File.Delete(file.FullName);
            File.CommitUpdate();
        }
    }

    public IFileSystemStructureLinkInfo CreateDirectory(DirectoryLink directory)
    {
        lock (File)
        {
            if (File.GetEntry(GetDirectoryCorrectName(directory.FullName)) == null)
            {
                File.BeginUpdate();
                File.AddDirectory(directory.FullName);
                File.CommitUpdate();
            }
        }

        return GetDirectoryInfo(directory.FullName)!;
    }
    public IFileSystemStructureLinkInfo MoveDirectory(DirectoryLink source, DirectoryLink destination)
    {
        var sourceName = GetDirectoryCorrectName(source.FullName);
        var destinationName = GetDirectoryCorrectName(destination.FullName);

        lock (File)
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
        }

        return GetDirectoryInfo(destination.FullName)!;
    }
    public void DeleteDirectory(DirectoryLink directory, bool recursive)
    {
        lock (File)
        {
            File.BeginUpdate();
            var entry = File.GetEntry(GetDirectoryCorrectName(directory.FullName));
            File.Delete(entry);
            File.CommitUpdate();
        }
    }
    public IList<IFileSystemStructureLinkInfo> GetLinks(DirectoryLink directory, FileSystem.ListingOptions options)
    {
        var directoryName = GetDirectoryCorrectName(directory.FullName);

        lock (File)
        {
            return File.Cast<ZipEntry>()
                .Where(x => x.Name != directoryName && x.Name.StartsWith(directoryName))
                .Select(x => GetInfo(x.Name, x))
                .Cast<IFileSystemStructureLinkInfo>()
                .ToList();
        }
    }

    public IFileSystemStructureLinkInfo UpdateMetadata(FileSystemStructureLink link, IFileSystemLinkMetadata metadata)
    {
        var isDirectory = link is DirectoryLink;
        var entryName = isDirectory ? GetDirectoryCorrectName(link.FullName) : link.FullName;

        lock (File)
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
        }

        return (isDirectory ? GetDirectoryInfo(link.FullName) : GetFileInfo(link.FullName))!;
    }

    private ZipLinkInfo? GetFileInfo(string fullName) => GetInfo(fullName) is { IsDirectory: false } info ? info : null;
    private ZipLinkInfo? GetDirectoryInfo(string fullName) => GetInfo(GetDirectoryCorrectName(fullName)) is { IsDirectory: true } info ? info : null;
    private ZipLinkInfo? GetInfo(string fullName) => File.GetEntry(fullName) is { } item ? GetInfo(fullName, item) : null;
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

    private List<ZipEntry> GetEntriesUnder(string directoryName) => File.Cast<ZipEntry>().Where(x => x.Name.StartsWith(directoryName, StringComparison.Ordinal)).ToList();

    private static string GetDirectoryCorrectName(string fullName)
    {
        return fullName[fullName.Length - 1] == Path.AltDirectorySeparatorChar
            ? fullName
            : fullName + Path.AltDirectorySeparatorChar;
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
                {
                    using var stream = Owner.ReadFile(FullName);
                    field = new FileHash(FileHashAlgorithm.Md5, HashHelper.Md5(stream));
                }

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
            var sb = new StringBuilder(hash.Length);

            for (var i = 0; i < hash.Length; i++)
                sb.Append(i.ToString("X2"));

            return sb.ToString().ToLower();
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
