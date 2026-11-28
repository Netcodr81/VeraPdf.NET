using System.Security.Cryptography;
using System.Text;
using VeraPdf.Parser.Cos;

namespace VeraPdf.Parser.Security;

public sealed class StandardPdfSecurityHandler : IPdfStreamDecryptor
{
    private readonly byte[] _fileKey;
    private readonly bool _aes;

    private StandardPdfSecurityHandler(byte[] fileKey, bool aes)
    {
        _fileKey = fileKey;
        _aes = aes;
    }

    public static StandardPdfSecurityHandler Authenticate(
        CosDictionary encryptionDictionary,
        CosValue? idValue,
        string password)
    {
        ArgumentNullException.ThrowIfNull(encryptionDictionary);
        ArgumentNullException.ThrowIfNull(password);

        if (GetName(encryptionDictionary, "Filter") != "Standard")
            throw new InvalidDataException("Unsupported PDF encryption filter.");
        var revision = GetInteger(encryptionDictionary, "R")
            ?? throw new InvalidDataException("The encryption revision /R is missing.");
        if (revision is < 2 or > 4)
            throw new InvalidDataException("Unsupported PDF encryption revision.");
        var o = GetString(encryptionDictionary, "O")
            ?? throw new InvalidDataException("The encryption dictionary /O entry is missing.");
        var u = GetString(encryptionDictionary, "U")
            ?? throw new InvalidDataException("The encryption dictionary /U entry is missing.");
        var length = GetInteger(encryptionDictionary, "Length") ?? 40;
        if (length is <= 0 or > 256 || length % 8 != 0)
            throw new InvalidDataException("The encryption key length is invalid.");

        var id = GetFirstIdBytes(idValue);
        var permissions = GetPermissionsBytes(encryptionDictionary);
        var paddedPassword = PadPassword(password);

        var ownerPassword = RecoverOwnerPassword(o, revision, length, paddedPassword);
        var candidatePasswords = new[] { paddedPassword, ownerPassword };
        foreach (var candidate in candidatePasswords)
        {
            var fileKey = ComputeFileKey(candidate, o, permissions, revision, length, id);
            if (MatchesUserKey(fileKey, u, id, revision))
                return new StandardPdfSecurityHandler(fileKey, IsAesCryptFilter(encryptionDictionary));
        }
        throw new InvalidDataException("The PDF password is incorrect.");
    }

    public byte[] Decrypt(byte[] data, CosKey objectKey) =>
        DecryptData(data, objectKey);

    public byte[] DecryptString(byte[] data, CosKey objectKey) =>
        DecryptData(data, objectKey);

    private byte[] DecryptData(byte[] data, CosKey objectKey)
    {
        var key = ComputeObjectKey(objectKey, _aes);
        if (!_aes)
            return Rc4(data, key);
        if (data.Length < 16)
            throw new InvalidDataException("An AES-encrypted PDF string or stream is truncated.");
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = data[..16];
        using var decryptor = aes.CreateDecryptor();
        var padded = decryptor.TransformFinalBlock(data, 16, data.Length - 16);
        var paddingLength = padded.Length == 0 ? 0 : padded[^1];
        if (paddingLength is <= 0 or > 16 || paddingLength > padded.Length)
            throw new InvalidDataException("An AES PDF block has invalid padding.");
        for (var index = padded.Length - paddingLength; index < padded.Length; index++)
            if (padded[index] != paddingLength)
                throw new InvalidDataException("An AES PDF block has invalid padding.");
        return padded[..^paddingLength];
    }

    private byte[] ComputeObjectKey(CosKey key, bool aes)
    {
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(_fileKey);
        md5.AppendData([
            (byte)key.ObjectNumber,
            (byte)(key.ObjectNumber >> 8),
            (byte)(key.ObjectNumber >> 16),
            (byte)key.Generation,
            (byte)(key.Generation >> 8)
        ]);
        if (aes)
            md5.AppendData([0x73, 0x41, 0x6c, 0x54]);
        var digest = md5.GetHashAndReset();
        return digest[..Math.Min(_fileKey.Length + 5, 16)];
    }

    private static byte[] ComputeFileKey(
        byte[] password,
        byte[] owner,
        byte[] permissions,
        int revision,
        int length,
        byte[] id)
    {
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(password);
        md5.AppendData(owner);
        md5.AppendData(permissions);
        md5.AppendData(id);
        if (revision >= 4)
            md5.AppendData([0xff, 0xff, 0xff, 0xff]);
        var digest = md5.GetHashAndReset();
        if (revision == 2)
            return digest[..5];
        var keyLength = length / 8;
        digest = digest[..keyLength];
        if (revision >= 3)
        {
            for (var i = 0; i < 50; i++)
                digest = MD5.HashData(digest);
        }
        return digest[..keyLength];
    }

    private static bool MatchesUserKey(
        byte[] fileKey,
        byte[] u,
        byte[] id,
        int revision)
    {
        if (revision == 2)
        {
            var revisionUser = Rc4([0x28, 0xbf, 0x4e, 0x5e, 0x4e, 0x75, 0x8a, 0x41,
                                 0x64, 0x00, 0x4e, 0x56, 0xff, 0xfa, 0x01, 0x08,
                                 0x2e, 0x2e, 0x00, 0xb6, 0xd0, 0x68, 0x3e, 0x80,
                                 0x2f, 0x0c, 0xa9, 0xfe, 0x64, 0x53, 0x69, 0x7a],
                                fileKey);
            return u.Length >= revisionUser.Length &&
                   u.AsSpan(0, revisionUser.Length).SequenceEqual(revisionUser);
        }

        var candidate = MD5.HashData([.. Padding(), .. id]);
        candidate = Rc4(candidate, fileKey);
        for (var i = 1; i < 20; i++)
            candidate = Rc4(candidate, fileKey.Select(value => (byte)(value ^ i)).ToArray());
        return u.Length >= 16 && u.AsSpan(0, 16).SequenceEqual(candidate);
    }

    private static byte[] RecoverOwnerPassword(byte[] o, int revision, int length, byte[] ownerPassword)
    {
        var digest = MD5.HashData(ownerPassword);
        if (revision >= 3)
            for (var i = 0; i < 50; i++)
                digest = MD5.HashData(digest);
        var result = o;
        var keyLength = revision == 2 ? 5 : length / 8;
        var key = digest[..Math.Min(keyLength, digest.Length)];
        for (var i = 19; i >= 0; i--)
            result = Rc4(result, key.Select(value => (byte)(value ^ i)).ToArray());
        return PadOwnerResult(result);
    }

    private static byte[] PadOwnerResult(byte[] result)
    {
        var padded = new byte[32];
        Array.Copy(result, padded, Math.Min(result.Length, 32));
        return padded;
    }

    private static byte[] Rc4(byte[] data, byte[] key)
    {
        var s = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();
        var j = 0;
        for (var i = 0; i < 256; i++)
        {
            j = (j + s[i] + key[i % key.Length]) & 0xff;
            (s[i], s[j]) = (s[j], s[i]);
        }
        j = 0;
        var iIndex = 0;
        var output = new byte[data.Length];
        for (var index = 0; index < data.Length; index++)
        {
            iIndex = (iIndex + 1) & 0xff;
            j = (j + s[iIndex]) & 0xff;
            (s[iIndex], s[j]) = (s[j], s[iIndex]);
            output[index] = (byte)(data[index] ^ s[(s[iIndex] + s[j]) & 0xff]);
        }
        return output;
    }

    private static byte[] PadPassword(string password)
    {
        var bytes = Encoding.Latin1.GetBytes(password);
        var padded = Padding();
        Array.Copy(bytes, padded, Math.Min(bytes.Length, 32));
        return padded;
    }

    private static byte[] Padding() =>
        [0x28, 0xbf, 0x4e, 0x5e, 0x4e, 0x75, 0x8a, 0x41,
         0x64, 0x00, 0x4e, 0x56, 0xff, 0xfa, 0x01, 0x08,
         0x2e, 0x2e, 0x00, 0xb6, 0xd0, 0x68, 0x3e, 0x80,
         0x2f, 0x0c, 0xa9, 0xfe, 0x64, 0x53, 0x69, 0x7a];

    private static byte[] GetPermissionsBytes(CosDictionary dictionary)
    {
        var value = GetInteger(dictionary, "P") ?? 0;
        var unsigned = unchecked((uint)value);
        return [(byte)unsigned, (byte)(unsigned >> 8), (byte)(unsigned >> 16), (byte)(unsigned >> 24)];
    }

    private static byte[] GetFirstIdBytes(CosValue? idValue)
    {
        if (idValue is CosArray array &&
            array.Values.Count > 0 &&
            array.Values[0] is CosString first)
            return first.Value;
        return idValue is CosString direct ? direct.Value : [];
    }

    private static bool IsAesCryptFilter(CosDictionary dictionary)
    {
        if (!dictionary.TryGetValue("CF", out var cfValue) ||
            cfValue is not CosDictionary cf ||
            !dictionary.TryGetValue("StrF", out var strfValue) ||
            strfValue is not CosName strf ||
            !cf.TryGetValue(strf.Text, out var filterValue) ||
            filterValue is not CosDictionary filter ||
            !filter.TryGetValue("CFM", out var cfmValue) ||
            cfmValue is not CosName cfm)
            return false;
        return cfm.Text is "AESV2" or "AESV3";
    }

    private static int? GetInteger(CosDictionary dictionary, string name) =>
        dictionary.TryGetValue(name, out var value) && value is CosInteger integer
            ? (int)integer.Value
            : null;

    private static string? GetName(CosDictionary dictionary, string name) =>
        dictionary.TryGetValue(name, out var value) && value is CosName cosName
            ? cosName.Text
            : null;

    private static byte[]? GetString(CosDictionary dictionary, string name) =>
        dictionary.TryGetValue(name, out var value) && value is CosString stringValue
            ? stringValue.Value
            : null;
}
