namespace TagBites.IO.Zip.Utils;

internal static class PathUtils
{
    public static string ToEntryName(string fullName) => fullName.TrimStart(Path.AltDirectorySeparatorChar);
    public static string CombineFullName(string parentFullName, string childName) => parentFullName.TrimEnd(Path.AltDirectorySeparatorChar) + Path.AltDirectorySeparatorChar + childName;

    public static string? GetChildName(string entryName, string directoryName)
    {
        if (entryName.Length <= directoryName.Length || !entryName.StartsWith(directoryName, StringComparison.Ordinal))
            return null;

        var separator = entryName.IndexOf(Path.AltDirectorySeparatorChar, directoryName.Length);
        return separator == -1
            ? entryName.Substring(directoryName.Length)
            : entryName.Substring(directoryName.Length, separator - directoryName.Length);
    }
    public static string GetDirectoryCorrectName(string fullName)
    {
        var entryName = ToEntryName(fullName);

        return entryName.Length == 0
            ? entryName
            : entryName + Path.AltDirectorySeparatorChar;
    }

    public static string NormalizeEntryName(string entryName)
    {
        if (entryName.Length > 0 && entryName[0] != Path.AltDirectorySeparatorChar && !entryName.EndsWith(".", StringComparison.Ordinal) && entryName.IndexOf('\\') < 0 && !entryName.Contains("//") && !entryName.Contains("./"))
            return entryName;

        var name = entryName.Replace('\\', Path.AltDirectorySeparatorChar);
        var segments = name.Split(Path.AltDirectorySeparatorChar).Where(x => x.Length > 0 && x != ".").ToList();

        return segments.Count > 0 && name[name.Length - 1] == Path.AltDirectorySeparatorChar
            ? string.Join("/", segments) + Path.AltDirectorySeparatorChar
            : string.Join("/", segments);
    }
    public static string GetParentEntryName(string entryName) => entryName.Substring(0, entryName.TrimEnd(Path.AltDirectorySeparatorChar).LastIndexOf(Path.AltDirectorySeparatorChar) + 1);
}
