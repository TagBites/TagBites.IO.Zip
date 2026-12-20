namespace TagBites.IO.Zip.Utils;

internal static class PathUtils
{
    public const char DirectorySeparator = '/';
    private const string DirectorySeparatorString = "/";
    private const char WindowsSeparator = '\\';
    private const string CurrentSegment = ".";
    private const string CurrentSegmentWithSeparator = CurrentSegment + DirectorySeparatorString;
    private const string EmptySegment = DirectorySeparatorString + DirectorySeparatorString;


    public static string ToEntryName(string fullName) => fullName.TrimStart(DirectorySeparator);
    public static string GetDirectoryCorrectName(string fullName)
    {
        var entryName = ToEntryName(fullName);

        return entryName.Length == 0
            ? entryName
            : entryName + DirectorySeparator;
    }

    public static string NormalizeEntryName(string entryName)
    {
        if (entryName.Length > 0 && entryName[0] != DirectorySeparator && !entryName.EndsWith(CurrentSegment, StringComparison.Ordinal) && entryName.IndexOf(WindowsSeparator) < 0 && !entryName.Contains(EmptySegment) && !entryName.Contains(CurrentSegmentWithSeparator))
            return entryName;

        var name = entryName.Replace(WindowsSeparator, DirectorySeparator);
        var segments = name.Split(DirectorySeparator).Where(x => x.Length > 0 && x != CurrentSegment).ToList();

        return segments.Count > 0 && name[name.Length - 1] == DirectorySeparator
            ? string.Join(DirectorySeparatorString, segments) + DirectorySeparator
            : string.Join(DirectorySeparatorString, segments);
    }
    public static string GetParentEntryName(string entryName) => entryName.Substring(0, entryName.TrimEnd(DirectorySeparator).LastIndexOf(DirectorySeparator) + 1);
    public static string? GetChildName(string entryName, string directoryName)
    {
        if (entryName.Length <= directoryName.Length || !entryName.StartsWith(directoryName, StringComparison.Ordinal))
            return null;

        var separator = entryName.IndexOf(DirectorySeparator, directoryName.Length);
        return separator == -1
            ? entryName.Substring(directoryName.Length)
            : entryName.Substring(directoryName.Length, separator - directoryName.Length);
    }

    public static string CombineFullName(string parentFullName, string childName) => parentFullName.TrimEnd(DirectorySeparator) + DirectorySeparator + childName;
}
