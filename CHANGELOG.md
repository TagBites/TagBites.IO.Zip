# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed
- Package description added for NuGet.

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

[Unreleased]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.2...HEAD
[1.2.2]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.1...1.2.2
[1.2.1]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.2.0...1.2.1
[1.2.0]: https://github.com/TagBites/TagBites.IO.Zip/compare/1.1.0...1.2.0
[1.1.0]: https://github.com/TagBites/TagBites.IO.Zip/releases/tag/1.1.0
