namespace TagBites.IO.Zip.Utils;

internal static class PathUtils
{
    public static string ToEntryName(string fullName) => fullName.TrimStart(Path.AltDirectorySeparatorChar);
    public static string CombineFullName(string parentFullName, string childName) => parentFullName.TrimEnd(Path.AltDirectorySeparatorChar) + Path.AltDirectorySeparatorChar + childName;

    public static bool IsDirectChild(string entryName, string directoryName)
    {
        if (entryName.Length <= directoryName.Length || !entryName.StartsWith(directoryName, StringComparison.Ordinal))
            return false;

        var separator = entryName.IndexOf(Path.AltDirectorySeparatorChar, directoryName.Length);
        return separator == -1 || separator == entryName.Length - 1;
    }
    public static string GetDirectoryCorrectName(string fullName)
    {
        var entryName = ToEntryName(fullName);

        return entryName.Length == 0 || entryName[entryName.Length - 1] == Path.AltDirectorySeparatorChar
            ? entryName
            : entryName + Path.AltDirectorySeparatorChar;
    }
}
