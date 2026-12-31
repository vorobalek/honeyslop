using System.Security.Cryptography;

namespace Honeyslop.Data.Requests;

public record EntryKey(byte[] Hash)
{
    public string HashHex => Convert.ToHexString(Hash);

    // Requests are looked up by the hash of what they ask for, so none of them finds a random one.
    public static EntryKey ForStatic()
    {
        return new EntryKey(RandomNumberGenerator.GetBytes(SHA256.HashSizeInBytes));
    }
}
