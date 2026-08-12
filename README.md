# TagBites.IO.Zip

[![Nuget](https://img.shields.io/nuget/v/TagBites.IO.Zip.svg)](https://www.nuget.org/packages/TagBites.IO.Zip/)
![.NET Standard 2.0](https://img.shields.io/badge/.NET%20Standard-2.0-512BD4)
[![License](https://img.shields.io/github/license/TagBites/TagBites.IO.Zip)](https://github.com/TagBites/TagBites.IO.Zip/blob/master/LICENSE.md)
[![Downloads](https://img.shields.io/nuget/dt/TagBites.IO.Zip.svg)](https://www.nuget.org/packages/TagBites.IO.Zip/)

ZIP archive file system support for [TagBites.IO](https://github.com/TagBites/TagBites.IO), built on [SharpZipLib](https://github.com/icsharpcode/SharpZipLib). Read and write the contents of a `.zip` file (optionally password-protected) through the same `FileSystem` API used for local disk and other storages.

## Install

```
dotnet add package TagBites.IO.Zip
```

Targets `netstandard2.0`. Depends on `SharpZipLib`.

## Usage

```csharp
using var fs = ZipFileSystem.Create("archive.zip");
// or, for a password-protected archive:
// using var fs = ZipFileSystem.Create("archive.zip", password: "secret");

var file = fs.GetFile("/reports/summary.txt");
file.WriteAllText("Hello world!");

var content = file.ReadAllText(); // "Hello world!"
```

Connection options, capabilities and limits: [documentation](https://tagbites.com/io/file-systems/zip).

## Links

- [Changelog](https://tagbites.com/io/changelog#zip)
