using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using VeraPdf.Parser.Cos;

namespace VeraPdf.Parser.Security;

public sealed class StandardPdfSecurityHandler : IPdfStreamDecryptor
{
    private readonly byte[] _fileKey;
    private readonly CryptMethod _streamMethod;
    private readonly CryptMethod _stringMethod;

    private StandardPdfSecurityHandler(
        byte[] fileKey,
        CryptMethod streamMethod,
        CryptMethod stringMethod)
    {
        _fileKey = fileKey;
        _streamMethod = streamMethod;
        _stringMethod = stringMethod;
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
        var version = GetInteger(encryptionDictionary, "V")
            ?? throw new InvalidDataException("The encryption version /V is missing.");
        var revision = GetInteger(encryptionDictionary, "R")
            ?? throw new InvalidDataException("The encryption revision /R is missing.");
        if (revision is < 2 or > 6 || revision == 5 && version != 5 ||
            revision == 6 && version != 5 ||
            revision == 4 && version != 4 ||
            revision == 3 && version is not (2 or 3) ||
            revision == 2 && version != 1)
            throw new InvalidDataException("Unsupported PDF encryption revision.");
        var o = GetString(encryptionDictionary, "O")
            ?? throw new InvalidDataException("The encryption dictionary /O entry is missing.");
        var u = GetString(encryptionDictionary, "U")
            ?? throw new InvalidDataException("The encryption dictionary /U entry is missing.");
        var length = GetInteger(encryptionDictionary, "Length") ?? 40;
        if (length is <= 0 or > 256 || length % 8 != 0)
            throw new InvalidDataException("The encryption key length is invalid.");
        var permissions = GetInteger(encryptionDictionary, "P")
            ?? throw new InvalidDataException("The encryption dictionary /P entry is missing.");
        var encryptMetadata = GetBoolean(encryptionDictionary, "EncryptMetadata") ?? true;

        if (revision is 5 or 6)
            return AuthenticateAes256(
                encryptionDictionary, password, o, u, permissions, encryptMetadata, revision);

        var id = GetFirstIdBytes(idValue);
        var paddedPassword = PadPassword(password);
        var fileKey = ComputeFileKey(paddedPassword, o, permissions, revision, length, id,
            encryptMetadata);
        if (!MatchesUserKey(fileKey, u, id, revision))
            throw new InvalidDataException("The PDF password is incorrect.");
        return new StandardPdfSecurityHandler(
            fileKey,
            GetCryptMethod(encryptionDictionary, "StmF", revision),
            GetCryptMethod(encryptionDictionary, "StrF", revision));
    }

    public byte[] Decrypt(byte[] data, CosKey objectKey) =>
        DecryptData(data, objectKey, _streamMethod);

    public byte[] DecryptString(byte[] data, CosKey objectKey) =>
        DecryptData(data, objectKey, _stringMethod);

    private byte[] DecryptData(byte[] data, CosKey objectKey, CryptMethod method)
    {
        if (method == CryptMethod.None)
            return data;
        if (method == CryptMethod.Rc4)
            return Rc4(data, ComputeObjectKey(objectKey, aes: false));

        var key = method == CryptMethod.AesV3
            ? _fileKey
            : ComputeObjectKey(objectKey, aes: true);
        if (data.Length < 32 || (data.Length - 16) % 16 != 0)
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

    private static StandardPdfSecurityHandler AuthenticateAes256(
        CosDictionary dictionary,
        string password,
        byte[] owner,
        byte[] user,
        int permissions,
        bool encryptMetadata,
        int revision)
    {
        if (GetInteger(dictionary, "Length") != 256)
            throw new InvalidDataException("AES-256 PDF encryption requires a 256-bit key.");
        var ownerEncryptedKey = GetString(dictionary, "OE")
            ?? throw new InvalidDataException("The encryption dictionary /OE entry is missing.");
        var userEncryptedKey = GetString(dictionary, "UE")
            ?? throw new InvalidDataException("The encryption dictionary /UE entry is missing.");
        var encryptedPermissions = GetString(dictionary, "Perms")
            ?? throw new InvalidDataException("The encryption dictionary /Perms entry is missing.");
        if (owner.Length != 48 || user.Length != 48 ||
            ownerEncryptedKey.Length != 32 || userEncryptedKey.Length != 32 ||
            encryptedPermissions.Length != 16)
            throw new InvalidDataException("The AES-256 encryption dictionary has invalid field lengths.");

        var passwordBytes = new UTF8Encoding(false, true).GetBytes(password);
        if (passwordBytes.Length > 127)
            passwordBytes = passwordBytes[..127];

        var validationHash = ComputePasswordHash(
            passwordBytes, user.AsSpan(32, 8), [], revision);
        byte[]? fileKey = null;
        if (CryptographicOperations.FixedTimeEquals(validationHash, user.AsSpan(0, 32)))
        {
            var keyHash = ComputePasswordHash(
                passwordBytes, user.AsSpan(40, 8), [], revision);
            fileKey = DecryptFileKey(userEncryptedKey, keyHash);
        }
        else
        {
            validationHash = ComputePasswordHash(
                passwordBytes, owner.AsSpan(32, 8), user, revision);
            if (CryptographicOperations.FixedTimeEquals(validationHash, owner.AsSpan(0, 32)))
            {
                var keyHash = ComputePasswordHash(
                    passwordBytes, owner.AsSpan(40, 8), user, revision);
                fileKey = DecryptFileKey(ownerEncryptedKey, keyHash);
            }
        }

        if (fileKey is null)
            throw new InvalidDataException("The PDF password is incorrect.");
        ValidatePermissions(encryptedPermissions, fileKey, permissions, encryptMetadata);

        var streamMethod = GetCryptMethod(dictionary, "StmF", revision);
        var stringMethod = GetCryptMethod(dictionary, "StrF", revision);
        if (streamMethod != CryptMethod.AesV3 || stringMethod != CryptMethod.AesV3)
            throw new InvalidDataException("AES-256 PDF encryption requires AESV3 stream and string filters.");
        return new StandardPdfSecurityHandler(fileKey, streamMethod, stringMethod);
    }

    private static byte[] DecryptFileKey(byte[] encryptedKey, byte[] key)
    {
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = new byte[16];
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(encryptedKey, 0, encryptedKey.Length);
    }

    private static void ValidatePermissions(
        byte[] encryptedPermissions,
        byte[] fileKey,
        int permissions,
        bool encryptMetadata)
    {
        using var aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        aes.Key = fileKey;
        using var decryptor = aes.CreateDecryptor();
        var decrypted = decryptor.TransformFinalBlock(
            encryptedPermissions, 0, encryptedPermissions.Length);
        var expectedPermissions = unchecked((uint)permissions);
        if (BinaryPrimitives.ReadUInt32LittleEndian(decrypted) != expectedPermissions ||
            !decrypted.AsSpan(4, 4).SequenceEqual(new byte[] { 0xff, 0xff, 0xff, 0xff }) ||
            decrypted[8] != (encryptMetadata ? (byte)'T' : (byte)'F') ||
            !decrypted.AsSpan(9, 3).SequenceEqual("adb"u8))
            throw new InvalidDataException("The AES-256 encryption dictionary /Perms entry is invalid.");
    }

    private static byte[] ComputePasswordHash(
        byte[] password,
        ReadOnlySpan<byte> salt,
        byte[] userKey,
        int revision)
    {
        var initial = new byte[password.Length + salt.Length + userKey.Length];
        password.CopyTo(initial, 0);
        salt.CopyTo(initial.AsSpan(password.Length));
        userKey.CopyTo(initial, password.Length + salt.Length);
        var hash = SHA256.HashData(initial);
        if (revision == 5)
            return hash;

        var round = 0;
        while (true)
        {
            var repeatedInput = new byte[(password.Length + hash.Length + userKey.Length) * 64];
            var offset = 0;
            for (var index = 0; index < 64; index++)
            {
                password.CopyTo(repeatedInput, offset);
                offset += password.Length;
                hash.CopyTo(repeatedInput, offset);
                offset += hash.Length;
                userKey.CopyTo(repeatedInput, offset);
                offset += userKey.Length;
            }

            using var aes = Aes.Create();
            aes.Key = hash.AsSpan(0, 16).ToArray();
            var encrypted = aes.EncryptCbc(
                repeatedInput, hash.AsSpan(16, 16), PaddingMode.None);
            var selector = GetModuloThree(encrypted.AsSpan(0, 16));
            hash = selector switch
            {
                0 => SHA256.HashData(encrypted),
                1 => SHA384.HashData(encrypted),
                _ => SHA512.HashData(encrypted)
            };
            round++;
            if (round >= 64 && encrypted[^1] <= round - 32)
                return hash[..32];
        }
    }

    private static int GetModuloThree(ReadOnlySpan<byte> value)
    {
        var remainder = 0;
        foreach (var item in value)
            remainder = (remainder * 256 + item) % 3;
        return remainder;
    }

    private static byte[] ComputeFileKey(
        byte[] password,
        byte[] owner,
        int permissions,
        int revision,
        int length,
        byte[] id,
        bool encryptMetadata)
    {
        var permissionBytes = GetPermissionsBytes(permissions);
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(password);
        md5.AppendData(owner);
        md5.AppendData(permissionBytes);
        md5.AppendData(id);
        if (revision >= 4 && !encryptMetadata)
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
        for (var i = 1; i <= 20; i++)
            candidate = Rc4(candidate, fileKey.Select(value => (byte)(value ^ i)).ToArray());
        return u.Length >= 16 && u.AsSpan(0, 16).SequenceEqual(candidate);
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

    private static byte[] GetPermissionsBytes(int value)
    {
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

    private static CryptMethod GetCryptMethod(
        CosDictionary dictionary,
        string filterName,
        int revision)
    {
        if (revision < 4)
            return CryptMethod.Rc4;
        if (!dictionary.TryGetValue(filterName, out var filterValue))
            return CryptMethod.None;
        if (filterValue is not CosName filter)
            throw new InvalidDataException($"The encryption dictionary /{filterName} entry is invalid.");
        if (filter.Text == "Identity")
            return CryptMethod.None;
        if (!dictionary.TryGetValue("CF", out var cfValue) ||
            cfValue is not CosDictionary cf ||
            !cf.TryGetValue(filter.Text, out var cryptFilterValue) ||
            cryptFilterValue is not CosDictionary cryptFilter)
            throw new InvalidDataException($"The crypt filter /{filter.Text} is missing or invalid.");
        if (!cryptFilter.TryGetValue("CFM", out var cfmValue))
            return CryptMethod.None;
        if (cfmValue is not CosName cfm)
            throw new InvalidDataException($"The crypt filter /{filter.Text} has an invalid /CFM entry.");
        return cfm.Text switch
        {
            "None" => CryptMethod.None,
            "V2" when revision == 4 => CryptMethod.Rc4,
            "AESV2" when revision == 4 => CryptMethod.AesV2,
            "AESV3" when revision is 5 or 6 => CryptMethod.AesV3,
            _ => throw new InvalidDataException($"Unsupported PDF crypt filter /{cfm.Text}.")
        };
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

    private static bool? GetBoolean(CosDictionary dictionary, string name) =>
        dictionary.TryGetValue(name, out var value) && value is CosBoolean boolean
            ? boolean.Value
            : null;

    private enum CryptMethod
    {
        None,
        Rc4,
        AesV2,
        AesV3
    }
}
