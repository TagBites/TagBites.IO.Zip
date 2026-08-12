# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.0.0] - 2026-08-23

### Added
- The last write time of an entry can be set through `UpdateMetadata`.
- `DirectoryLink.Move` moves a directory with everything below it.

### Changed
- Requires `TagBites.IO` 2.0.0.
- The license is Apache-2.0, previously MIT.

### Performance
- Moving a file rewrites the archive once instead of twice.
- Moving a directory or changing a last write time streams each entry instead of holding its content in memory.

### Fixed
- `GetLinks`, `GetFiles` and `GetDirectories` return only the direct children of a directory, previously every entry below it at any depth.
- Deleting a directory that holds files or subdirectories throws `IOException` unless `recursive` is set, previously the directory was removed and its content stayed in the archive.
- `Exists`, `GetExistingLink` and `Refresh` report a directory that is present in the archive, previously it was reported as missing.
- The archive root is a usable directory, so `/` can be listed and written to.
- `FileHash` reports the content of a file, previously every file in an archive reported the same value.
- A read stream can be closed on a thread other than the one that opened it.
- Writing a `null` stream throws `ArgumentNullException`.

## [1.2.2] - 2024-09-11

### Added
- Password for reading and writing encrypted archives (`ZipFileSystem.Create(fullName, password)`).

### Changed
- The file system kind is reported through the `KnowFileSystemKind` enum instead of a string.
- Updated to `SharpZipLib` 1.4.2.

## [1.2.1] - 2024-03-21

### Added
- File system name and kind.

### Removed
- The `CorrectPath` method, now provided by the core library.

## [1.2.0] - 2023-02-04

### Changed
- Updated to the current core library version.

## [1.1.0] - 2021-10-22

### Added
- First release. ZIP archive support for `TagBites.IO`, built on `SharpZipLib`.

[2.0.0]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.2...2.0.0
[1.2.2]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.1...1.2.2
[1.2.1]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.0...1.2.1
[1.2.0]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.1.0...1.2.0
[1.1.0]: https://github.com/TagBites/TagBites.IO.Zip/releases/tag/1.1.0
