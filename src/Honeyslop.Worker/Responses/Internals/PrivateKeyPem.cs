using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Honeyslop.Worker.Responses.Internals;

// Keys of the kind a file claims to have, new and used nowhere. A model fills them with zeros.
internal static class PrivateKeyPem
{
    private const int RsaBits = 2048;
    private const int OpenSshLineLength = 70;
    private const int OpenSshBlock = 8;

    public static string Create(string label)
    {
        if (label.StartsWith("EC ", StringComparison.Ordinal))
        {
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return ec.ExportECPrivateKeyPem();
        }

        using var rsa = RSA.Create(RsaBits);
        return label.Split(' ')[0] switch
        {
            "OPENSSH" => OpenSsh(rsa.ExportParameters(true)),
            "RSA" => rsa.ExportRSAPrivateKeyPem(),
            _ => rsa.ExportPkcs8PrivateKeyPem(),
        };
    }

    // The openssh-key-v1 format, without a passphrase.
    private static string OpenSsh(RSAParameters key)
    {
        var name = "ssh-rsa"u8.ToArray();
        var check = RandomNumberGenerator.GetBytes(4);
        byte[] secret =
        [
            .. check,
            .. check,
            .. Text(name),
            .. Number(key.Modulus!),
            .. Number(key.Exponent!),
            .. Number(key.D!),
            .. Number(key.InverseQ!),
            .. Number(key.P!),
            .. Number(key.Q!),
            .. Text([]),
        ];
        var padding = Enumerable
            .Range(1, (OpenSshBlock - secret.Length % OpenSshBlock) % OpenSshBlock)
            .Select(x => (byte)x);
        byte[] all =
        [
            .. "openssh-key-v1\0"u8,
            .. Text("none"u8.ToArray()),
            .. Text("none"u8.ToArray()),
            .. Text([]),
            .. Length(1),
            .. Text([.. Text(name), .. Number(key.Exponent!), .. Number(key.Modulus!)]),
            .. Text([.. secret, .. padding]),
        ];
        var lines = Convert.ToBase64String(all).Chunk(OpenSshLineLength).Select(x => new string(x));
        return new StringBuilder("-----BEGIN OPENSSH PRIVATE KEY-----\n")
            .AppendJoin('\n', lines)
            .Append("\n-----END OPENSSH PRIVATE KEY-----")
            .ToString();
    }

    private static byte[] Length(int value)
    {
        var bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    private static byte[] Text(byte[] value)
    {
        return [.. Length(value.Length), .. value];
    }

    // Without leading zeros, but with one where the first bit would read as a minus.
    private static byte[] Number(byte[] value)
    {
        var digits = value.SkipWhile(x => x == 0).ToArray();
        return Text(digits[0] >= 0x80 ? [0, .. digits] : digits);
    }
}
