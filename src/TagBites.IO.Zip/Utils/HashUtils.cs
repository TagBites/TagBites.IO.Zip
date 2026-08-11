using System.Security.Cryptography;
using System.Text;

namespace TagBites.IO.Zip.Utils;

internal static class HashUtils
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
