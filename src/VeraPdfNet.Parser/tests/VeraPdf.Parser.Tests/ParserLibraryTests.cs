namespace VeraPdf.Parser.Tests;

using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Io;
using VeraPdf.Parser.Parser;
using System.Text;
using VeraPdf.Parser.Security;
using VeraPdf.Parser.Filters;
using VeraPdf.Parser.Pd;
using VeraPdf.Parser.Fonts;
using System.Security.Cryptography;

public class ParserLibraryTests
{
    [Fact]
    public void LibraryHasStableName()
    {
        Assert.Equal("VeraPdf.Parser", ParserLibrary.Name);
    }

    [Fact]
    public void RevisionTwoEncryptedPdfDecryptsStringWithKnownPassword()
    {
        var password = "secret";
        var id = new byte[16];
        for (var index = 0; index < id.Length; index++)
            id[index] = (byte)(0x10 + index);
        var o = new byte[32];
        var permissions = unchecked((uint)-4);
        var permissionBytes = new[]
        {
            (byte)permissions,
            (byte)(permissions >> 8),
            (byte)(permissions >> 16),
            (byte)(permissions >> 24)
        };
        var paddedPassword = PadPasswordForSecurityTest(password);
        using var keyHash = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        keyHash.AppendData(paddedPassword);
        keyHash.AppendData(o);
        keyHash.AppendData(permissionBytes);
        keyHash.AppendData(id);
        var fileKey = keyHash.GetHashAndReset()[..5];
        var u = Rc4ForTest(PaddingForSecurityTest(), fileKey);
        var plaintext = Encoding.ASCII.GetBytes("classified");
        var objectKey = new CosKey(3, 0);
        using var objectHash = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        objectHash.AppendData(fileKey);
        objectHash.AppendData([
            (byte)objectKey.ObjectNumber,
            (byte)(objectKey.ObjectNumber >> 8),
            (byte)(objectKey.ObjectNumber >> 16),
            (byte)objectKey.Generation,
            (byte)(objectKey.Generation >> 8)
        ]);
        var encryptedObjectKey = objectHash.GetHashAndReset()[..10];
        var ciphertext = Rc4ForTest(plaintext, encryptedObjectKey);

        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pages = "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n";
        var encrypt = $"4 0 obj\n<< /Filter /Standard /V 1 /R 2 /Length 40 /P -4 " +
                      $"/O <{Convert.ToHexString(o).ToLowerInvariant()}> " +
                      $"/U <{Convert.ToHexString(u).ToLowerInvariant()}> >>\nendobj\n";
        var text = $"3 0 obj\n<{Convert.ToHexString(ciphertext).ToLowerInvariant()}>\nendobj\n";
        var pdf = new StringBuilder(prefix);
        var offsets = new long[5];
        offsets[1] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(catalog);
        offsets[2] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(pages);
        offsets[3] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(text);
        offsets[4] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(encrypt);
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 5\n");
        pdf.Append("0000000000 65535 f \n");
        for (var objectNumber = 1; objectNumber <= 4; objectNumber++)
            pdf.Append($"{offsets[objectNumber]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 5 /Root 1 0 R ");
        pdf.Append($"/Encrypt 4 0 R /ID [<{Convert.ToHexString(id).ToLowerInvariant()}> ");
        pdf.Append($"<{Convert.ToHexString(id).ToLowerInvariant()}>] >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf.ToString())),
            "secret",
            leaveOpen: false);
        Assert.True(reader.IsEncrypted);
        Assert.Null(reader.EncryptionError);
        var resolved = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(3, 0)));
        var value = Assert.IsType<CosString>(resolved.Value);
        Assert.Equal("classified", value.Text);

        using var wrongPassword = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf.ToString())),
            "wrong",
            leaveOpen: false);
        Assert.True(wrongPassword.IsEncrypted);
        Assert.Equal("The PDF password is incorrect.", wrongPassword.EncryptionError);
    }

    [Fact]
    public void RevisionThreeEncryptedPdfAuthenticatesKnownPassword()
    {
        const string password = "secret";
        var id = Enumerable.Range(0, 16).Select(index => (byte)(0x20 + index)).ToArray();
        var o = new byte[32];
        var p = unchecked((int)-4);
        var permissionBytes = LowOrderPermissions(p);
        var fileKey = ComputeRevisionThreeOrFourFileKey(
            password, o, permissionBytes, id, 128,
            encryptMetadata: true);
        var u = ComputeRevisionThreeOrFourUserKey(fileKey, id);
        var rc4ObjectKey = ComputeRc4ObjectKey(fileKey, new CosKey(3, 0));
        var ciphertext = Rc4ForTest(Encoding.ASCII.GetBytes("classified"), rc4ObjectKey);
        var pdf = CreateEncryptedR2OrR3Pdf(3, 128, o, u, id, ciphertext);
        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.Latin1.GetBytes(pdf)),
            password,
            leaveOpen: false);
        Assert.True(reader.IsEncrypted);
        Assert.Null(reader.EncryptionError);
        var resolved = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(3, 0)));
        var text = Assert.IsType<CosString>(resolved.Value);
        Assert.Equal("classified", text.Text);
    }

    [Fact]
    public void RevisionFourAesEncryptedStringDecryptsWithKnownPassword()
    {
        const string password = "secret";
        var id = Enumerable.Range(0, 16).Select(index => (byte)(0x40 + index)).ToArray();
        var o = new byte[32];
        var p = unchecked((int)-4);
        var fileKey = ComputeRevisionThreeOrFourFileKey(
            password, o, LowOrderPermissions(p), id, 128,
            encryptMetadata: true);
        var u = ComputeRevisionThreeOrFourUserKey(fileKey, id);
        var iv = Enumerable.Range(0, 16).Select(index => (byte)(0x80 + index)).ToArray();
        var aesObjectKey = ComputeAesObjectKey(fileKey, new CosKey(3, 0));
        var plaintext = Encoding.ASCII.GetBytes("classified");
        var padded = PadAesPkcs7(plaintext);
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = aesObjectKey;
        aes.IV = iv;
        using var encryptor = aes.CreateEncryptor();
        var encrypted = encryptor.TransformFinalBlock(padded, 0, padded.Length);
        var ciphertext = iv.Concat(encrypted).ToArray();

        var pdf = CreateEncryptedR4AesPdf(o, u, id, ciphertext);
        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)),
            password,
            leaveOpen: false);
        Assert.True(reader.IsEncrypted);
        Assert.Null(reader.EncryptionError);
        var resolved = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(3, 0)));
        var text = Assert.IsType<CosString>(resolved.Value);
        Assert.Equal("classified", text.Text);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void RevisionFiveAndSixAes256DecryptsWithUserAndOwnerPasswords(int revision)
    {
        var pdf = CreateEncryptedAes256Pdf(revision, "secret", "owner-secret");
        foreach (var password in new[] { "secret", "owner-secret" })
        {
            using var reader = PdfDocumentReader.Open(
                new MemoryStream(Encoding.Latin1.GetBytes(pdf)),
                password,
                leaveOpen: false);
            Assert.True(reader.IsEncrypted);
            Assert.Null(reader.EncryptionError);
            var resolved = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(3, 0)));
            var text = Assert.IsType<CosString>(resolved.Value);
            Assert.Equal("classified", text.Text);
            var streamObject = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(5, 0)));
            var decryptedStream = Assert.IsType<CosStream>(streamObject.Value);
            Assert.Equal("stream-content", Encoding.ASCII.GetString(decryptedStream.RawData));
        }

        using var wrongPassword = PdfDocumentReader.Open(
            new MemoryStream(Encoding.Latin1.GetBytes(pdf)),
            "wrong",
            leaveOpen: false);
        Assert.Equal("The PDF password is incorrect.", wrongPassword.EncryptionError);
    }

    [Fact]
    public void QpdfReferenceTraditionalXrefFixtureResolvesStream()
    {
        using var reader = PdfDocumentReader.Open(GetPhase2FixturePath("traditional-xref.pdf"));

        Assert.Equal(1.4f, reader.PdfVersion);
        Assert.Equal("BT (phase2-reference) Tj ET", GetStreamText(reader, 4));
    }

    [Fact]
    public void QpdfReferenceXrefAndObjectStreamFixtureResolvesCompressedObjects()
    {
        using var reader = PdfDocumentReader.Open(GetPhase2FixturePath("xref-object-streams.pdf"));

        Assert.Equal(1.5f, reader.PdfVersion);
        var pagesObject = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(3, 0)));
        var pages = Assert.IsType<CosDictionary>(pagesObject.Value);
        Assert.True(pages.TryGetValue("Count", out var count));
        Assert.Equal(1, Assert.IsType<CosInteger>(count).Value);
        Assert.Equal("BT (phase2-reference) Tj ET", GetStreamText(reader, 5));
    }

    [Fact]
    public void QpdfReferenceIncrementalFixtureUsesLatestObjectRevision()
    {
        using var reader = PdfDocumentReader.Open(GetPhase2FixturePath("incremental-revision.pdf"));

        Assert.Equal(1.4f, reader.PdfVersion);
        Assert.Equal("BT (incremental-revision) Tj ET", GetStreamText(reader, 4));
    }

    [Fact]
    public void QpdfReferenceRevisionSixFixtureDecryptsWithUserAndOwnerPasswords()
    {
        foreach (var password in new[] { "secret", "owner-secret" })
        {
            using var reader = PdfDocumentReader.Open(
                GetPhase2FixturePath("aes256-r6.pdf"), password);

            Assert.True(reader.IsEncrypted);
            Assert.Null(reader.EncryptionError);
            Assert.Equal("BT (phase2-reference) Tj ET", GetStreamText(reader, 4));
        }
    }

    [Fact]
    public void QpdfReferenceRevisionFiveFixtureDecryptsWithUserAndOwnerPasswords()
    {
        foreach (var password in new[] { "secret", "owner-secret" })
        {
            using var reader = PdfDocumentReader.Open(
                GetPhase2FixturePath("aes256-r5.pdf"), password);

            Assert.True(reader.IsEncrypted);
            Assert.Null(reader.EncryptionError);
            Assert.Equal("BT (phase2-reference) Tj ET", GetStreamText(reader, 4));
        }
    }

    [Fact]
    public void MalformedQpdfReferenceFixtureRejectsInvalidStartXref()
    {
        Assert.Throws<IOException>(() =>
            PdfDocumentReader.Open(GetPhase2FixturePath("malformed-startxref.pdf")));
    }

    [Fact]
    public void MalformedQpdfReferenceFixtureRejectsMismatchedObjectHeader()
    {
        using var reader = PdfDocumentReader.Open(
            GetPhase2FixturePath("malformed-object-header.pdf"));

        Assert.Throws<IOException>(() => reader.Resolve(new CosKey(4, 0)));
    }

    [Fact]
    public void StandardSecurityAuthenticatesRevisionTwoEmptyPassword()
    {
        var padding = new byte[32];
        var paddingBytes = new byte[]
        {
            0x28, 0xbf, 0x4e, 0x5e, 0x4e, 0x75, 0x8a, 0x41,
            0x64, 0x00, 0x4e, 0x56, 0xff, 0xfa, 0x01, 0x08,
            0x2e, 0x2e, 0x00, 0xb6, 0xd0, 0x68, 0x3e, 0x80,
            0x2f, 0x0c, 0xa9, 0xfe, 0x64, 0x53, 0x69, 0x7a
        };
        Array.Copy(paddingBytes, padding, padding.Length);
        var owner = new byte[32];
        var id = new byte[16];
        var permissions = new byte[] { 0xfc, 0xff, 0xff, 0xff };
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(padding);
        md5.AppendData(owner);
        md5.AppendData(permissions);
        md5.AppendData(id);
        var fileKey = md5.GetHashAndReset()[..5];
        var u = Rc4ForTest(paddingBytes, fileKey);

        var encryption = new CosDictionary();
        encryption.Set("Filter", new CosName("Standard"u8.ToArray()));
        encryption.Set("R", new CosInteger(2));
        encryption.Set("V", new CosInteger(1));
        encryption.Set("O", new CosString(owner, false, true, 0));
        encryption.Set("U", new CosString(u, false, true, 0));
        encryption.Set("P", new CosInteger(-4));
        var ids = new CosArray();
        ids.Add(new CosString(id, false, true, 0));

        var handler = StandardPdfSecurityHandler.Authenticate(encryption, ids, "");
        Assert.NotNull(handler);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(10239)]
    [InlineData(15000)]
    public void SeekableStreamPreservesContents(int size)
    {
        var original = Enumerable.Range(0, size).Select(value => (byte)value).ToArray();
        using var source = new MemoryStream(original);
        using var seekable = PdfSeekableStream.Create(source);

        Assert.Equal(original.Length, seekable.StreamLength);
        Assert.Equal(0, seekable.ReadByte());
        Assert.Equal(1, seekable.ReadByte());

        seekable.Seek(0);
        var copy = new byte[original.Length];
        Assert.Equal(original.Length, seekable.Read(copy, 0, copy.Length));
        Assert.Equal(original, copy);
    }

    [Fact]
    public void SeekableSubstreamHasIndependentPosition()
    {
        using var source = new MemoryStream("0123456789"u8.ToArray());
        using var original = PdfSeekableStream.Create(source);
        original.Seek(4);
        using var substream = original.GetSubstream(2, 5);

        Assert.Equal(0, substream.Offset);
        Assert.Equal(5, substream.StreamLength);
        Assert.Equal('2', substream.ReadByte());
        Assert.Equal('3', substream.ReadByte());
        Assert.Equal(2, substream.Offset);
        Assert.Equal('4', original.Peek());
    }

    [Fact]
    public void LexerReadsPdfValues()
    {
        var bytes = Encoding.ASCII.GetBytes("% comment\r\n[12 -3.5 /A#20 null true] << /Length 5 >>");
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var lexer = new PdfLexer(source);

        Assert.Equal(PdfTokenType.OpenArray, lexer.NextToken().Type);
        var integer = lexer.NextToken();
        Assert.Equal(PdfTokenType.Integer, integer.Type);
        Assert.Equal(12, integer.IntegerValue);
        Assert.Equal(PdfTokenType.Real, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Name, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Keyword, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Keyword, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.CloseArray, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.OpenDictionary, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Name, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Integer, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.CloseDictionary, lexer.NextToken().Type);
    }

    [Fact]
    public void LexerReadsLiteralHexAndNameEscapes()
    {
        var bytes = Encoding.Latin1.GetBytes("(A\\(B\\)\\\\C\\101) <48656c6c6f> /Type#20Name");
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var lexer = new PdfLexer(source);

        var literal = lexer.NextToken();
        Assert.Equal(PdfTokenType.LiteralString, literal.Type);
        Assert.Equal("A(B)\\CA", Encoding.Latin1.GetString(literal.Bytes!));

        var hex = lexer.NextToken();
        Assert.Equal(PdfTokenType.HexString, hex.Type);
        Assert.Equal("Hello", Encoding.ASCII.GetString(hex.Bytes!));

        var name = lexer.NextToken();
        Assert.Equal(PdfTokenType.Name, name.Type);
        Assert.Equal("Type Name", Encoding.Latin1.GetString(name.Bytes!));
    }

    [Fact]
    public void CosParserPreservesStringSyntaxMetadata()
    {
        var bytes = Encoding.ASCII.GetBytes("(literal) <41 4G 2>");
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var parser = new PdfCosParser(source);

        var literal = Assert.IsType<CosString>(parser.NextValue());
        Assert.False(literal.IsHex);
        Assert.True(literal.ContainsOnlyHex);
        Assert.Equal(0, literal.HexCount);

        var hex = Assert.IsType<CosString>(parser.NextValue());
        Assert.True(hex.IsHex);
        Assert.False(hex.ContainsOnlyHex);
        Assert.Equal(5, hex.HexCount);
        Assert.Equal(new byte[] { 0x41, 0x42 }, hex.Value);
    }

    [Fact]
    public void CosStringTextUsesBomAndPdfDocEncoding()
    {
        Assert.Equal("\u2022", new CosString([0x80]).Text);
        Assert.Equal("é", new CosString([0xFE, 0xFF, 0x00, 0xE9]).Text);
        Assert.Equal("é", new CosString([0xEF, 0xBB, 0xBF, 0xC3, 0xA9]).Text);
    }

    [Fact]
    public void CosParserReadsArrayDictionaryAndIndirectReference()
    {
        var bytes = Encoding.ASCII.GetBytes("[null 4 0 R << /Name /Example >>]");
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var parser = new PdfCosParser(source);

        var array = Assert.IsType<CosArray>(parser.NextValue());
        Assert.IsType<CosNull>(array.Values[0]);
        Assert.IsType<CosIndirectReference>(array.Values[1]);
        Assert.IsType<CosDictionary>(array.Values[2]);
    }

    [Fact]
    public void ContentStreamParsesTextMarkedContentAndGraphicsOperators()
    {
        var data = Encoding.ASCII.GetBytes(
            "/Span BMC /Span << /MCID 1 >> BDC BT /F1 12 Tf (Hello) Tj ET EMC 10 20 m 30 40 l S");
        var stream = new CosStream(
            new CosDictionary(),
            data);
        var content = new PdfContentStream(stream);
        Assert.Contains("Tj", Encoding.ASCII.GetString(content.GetDecodedData()));
        var operators = content.GetOperators();

        Assert.Contains(operators, operatorData => operatorData.Name == "BMC");
        Assert.Contains(operators, operatorData => operatorData.Name == "BDC");
        Assert.Contains(operators, operatorData => operatorData.Name == "BT");
        var markedContent = Assert.Single(operators,
            operatorData => operatorData.Name == "BDC");
        var properties = Assert.IsType<CosDictionary>(markedContent.Operands[1].Value);
        Assert.Equal(1, Assert.IsType<CosInteger>(properties.Entries["MCID"]).Value);
        Assert.Contains(operators, operatorData => operatorData.Name == "Tf");
        Assert.Contains(operators, operatorData => operatorData.Name == "Tj");
        Assert.Contains(operators, operatorData => operatorData.Name == "ET");
        Assert.Contains(operators, operatorData => operatorData.Name == "EMC");
        Assert.Contains(operators, operatorData => operatorData.Name == "m");
        Assert.Contains(operators, operatorData => operatorData.Name == "l");
        Assert.Contains(operators, operatorData => operatorData.Name == "S");
    }

    [Fact]
    public void ContentStreamDecodesLiteralAndHexTextOperands()
    {
        var data = Encoding.Latin1.GetBytes("(\u0080) Tj <FEFF00E9> Tj");
        var operators = new PdfContentStream(
                new CosStream(new CosDictionary(), data))
            .GetOperators();

        Assert.Equal("\u2022", Assert.Single(operators[0].Operands).Text);
        Assert.Equal("é", Assert.Single(operators[1].Operands).Text);
    }

    [Fact]
    public void CosStreamUsesDirectLength()
    {
        var bytes = Encoding.Latin1.GetBytes("<< /Length 5 >>\nstream\nhello\nendstream");
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var lexer = new PdfLexer(source);
        Assert.Equal(PdfTokenType.OpenDictionary, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Name, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.Integer, lexer.NextToken().Type);
        Assert.Equal(PdfTokenType.CloseDictionary, lexer.NextToken().Type);
        source.Seek(0);
        var parser = new PdfCosParser(source);

        var dictionary = Assert.IsType<CosDictionary>(parser.NextValue());
        var streamKeyword = parser.Lexer.NextToken();
        Assert.Equal(PdfTokenType.Keyword, streamKeyword.Type);

        var stream = parser.ReadStream(dictionary);
        Assert.Equal("hello", Encoding.ASCII.GetString(stream.RawData));
        Assert.True(stream.StreamKeywordCRLFCompliant);
        Assert.True(stream.EndstreamKeywordEOLCompliant);
    }

    [Theory]
    [InlineData("stream\r\nx\r\nendstream", true, true)]
    [InlineData("stream\nx\nendstream", true, true)]
    [InlineData("stream\rx\nendstream", false, true)]
    [InlineData("stream\nxendstream", true, false)]
    public void CosStreamRetainsKeywordSpacing(
        string sourceText,
        bool expectedStreamSpacing,
        bool expectedEndstreamSpacing)
    {
        var bytes = Encoding.Latin1.GetBytes("<< /Length 1 >>" + sourceText);
        using var source = PdfSeekableStream.Create(new MemoryStream(bytes));
        var parser = new PdfCosParser(source);
        var dictionary = Assert.IsType<CosDictionary>(parser.NextValue());
        Assert.Equal(PdfTokenType.Keyword, parser.Lexer.NextToken().Type);

        var stream = parser.ReadStream(dictionary);

        Assert.Equal(expectedStreamSpacing, stream.StreamKeywordCRLFCompliant);
        Assert.Equal(expectedEndstreamSpacing, stream.EndstreamKeywordEOLCompliant);
    }

    [Fact]
    public void DocumentReaderResolvesIndirectStreamLength()
    {
        var prefix = "%PDF-1.7\n";
        var lengthObject = "2 0 obj\n5\nendobj\n";
        var streamObject = "1 0 obj\n<< /Length 2 0 R >>\nstream\nhello\nendstream\nendobj\n";
        var catalogObject = "3 0 obj\n<< /Type /Catalog >>\nendobj\n";

        var lengthOffset = Encoding.ASCII.GetByteCount(prefix);
        var streamOffset = lengthOffset + Encoding.ASCII.GetByteCount(lengthObject);
        var catalogOffset = streamOffset + Encoding.ASCII.GetByteCount(streamObject);
        var pdf = prefix + lengthObject + streamObject + catalogObject;
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf);
        pdf += "xref\n0 4\n" +
            "0000000000 65535 f \n" +
            $"{streamOffset:0000000000} 00000 n \n" +
            $"{lengthOffset:0000000000} 00000 n \n" +
            $"{catalogOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 4 /Root 3 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);
        var indirect = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(1, 0)));
        var stream = Assert.IsType<CosStream>(indirect.Value);

        Assert.Equal("hello", Encoding.Latin1.GetString(stream.RawData));
    }

    [Theory]
    [InlineData("<< /Length -1 >>stream\nx\nendstream")]
    [InlineData("<< /Length 2147483648 >>stream\nx\nendstream")]
    [InlineData("<< >>stream\nx\nendstream")]
    public void CosStreamRejectsInvalidLength(string source)
    {
        using var bytes = new MemoryStream(Encoding.Latin1.GetBytes(source));
        using var seekable = PdfSeekableStream.Create(bytes);
        var parser = new PdfCosParser(seekable);

        var dictionary = Assert.IsType<CosDictionary>(parser.NextValue());
        Assert.Throws<IOException>(() => parser.ReadStream(dictionary));
    }

    [Fact]
    public void SeekableStreamRejectsConfiguredMaximum()
    {
        PdfSeekableStream.MaximumStreamSize = 4;
        try
        {
            Assert.Throws<PdfResourceLimitExceededException>(() =>
                PdfSeekableStream.Create(new MemoryStream(new byte[5])));
        }
        finally
        {
            PdfSeekableStream.MaximumStreamSize = null;
        }
    }

    [Fact]
    public void SeekableStreamSupportsUnread()
    {
        using var source = PdfSeekableStream.Create(new MemoryStream(new byte[] { 10, 20 }));

        Assert.Equal(10, source.ReadByte());
        source.Unread();
        Assert.Equal(10, source.ReadByte());
    }

    [Fact]
    public void TraditionalXrefOpensAndResolvesIndirectObject()
    {
        var prefix = "%PDF-1.7\n";
        var objectOne = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var objectTwo = "2 0 obj\n<< /Type /Pages /Count 0 /Kids [] >>\nendobj\n";
        var objectOneOffset = Encoding.ASCII.GetByteCount(prefix);
        var objectTwoOffset = objectOneOffset + Encoding.ASCII.GetByteCount(objectOne);
        var xrefOffset = objectTwoOffset + Encoding.ASCII.GetByteCount(objectTwo);
        var pdf =
            prefix +
            objectOne +
            objectTwo +
            "xref\n0 3\n" +
            "0000000000 65535 f \n" +
            $"{objectOneOffset:0000000000} 00000 n \n" +
            $"{objectTwoOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 3 /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);

        Assert.Equal(1.7f, reader.PdfVersion);
        Assert.Equal(3, reader.Keys.Count);
        var objectValue = reader.Resolve(new CosKey(1, 0));
        var indirect = Assert.IsType<CosIndirectObject>(objectValue);
        var dictionary = Assert.IsType<CosDictionary>(indirect.Value);
        Assert.True(dictionary.TryGetValue("Type", out var type));
        Assert.Equal("Catalog", Assert.IsType<CosName>(type).Text);
    }

    [Fact]
    public void XrefStreamRejectsNegativeFieldWidthsAndIndexValues()
    {
        var prefix = "%PDF-1.7\n";
        var xrefHeader =
            "5 0 obj\n<< /Type /XRef /Size 2 /Root 1 0 R /W [-1 4 2] /Index [0 2] /Length 14 >>\n";
        var xrefOffset = Encoding.ASCII.GetByteCount(prefix);
        var pdf = prefix + xrefHeader +
            "stream\n" + new string((char)0, 14) + "\nendstream\nendobj\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        var exception = Assert.Throws<IOException>(() =>
            PdfDocumentReader.Open(new MemoryStream(Encoding.Latin1.GetBytes(pdf))));
        Assert.Contains("field width", exception.Message, StringComparison.OrdinalIgnoreCase);

        xrefHeader =
            "5 0 obj\n<< /Type /XRef /Size 2 /Root 1 0 R /W [1 4 2] /Index [0 -1] /Length 14 >>\n";
        pdf = prefix + xrefHeader +
            "stream\n" + new string((char)0, 14) + "\nendstream\nendobj\n" +
            $"startxref\n{xrefOffset}\n%%EOF";
        exception = Assert.Throws<IOException>(() =>
            PdfDocumentReader.Open(new MemoryStream(Encoding.Latin1.GetBytes(pdf))));
        Assert.Contains("negative", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void XrefStreamReadsEntriesAndTrailer()
    {
        var prefix = "%PDF-1.7\n";
        var objectOne = "1 0 obj\n<< /Name /Example >>\nendobj\n";
        var objectOneOffset = Encoding.ASCII.GetByteCount(prefix);
        var xrefObjectOffset = objectOneOffset + Encoding.ASCII.GetByteCount(objectOne);
        var xrefHeader =
            "5 0 obj\n<< /Type /XRef /Size 2 /Root 1 0 R /W [1 4 2] /Index [0 2] /Length 14 >>\n";

        var raw = new byte[14];
        raw[0] = 0;
        for (var i = 1; i <= 4; i++) raw[i] = 0;
        raw[5] = 255; raw[6] = 255;

        raw[7] = 1;
        raw[8] = (byte)(objectOneOffset >> 24);
        raw[9] = (byte)(objectOneOffset >> 16);
        raw[10] = (byte)(objectOneOffset >> 8);
        raw[11] = (byte)objectOneOffset;
        raw[12] = 0;
        raw[13] = 0;

        var pdf =
            prefix +
            objectOne +
            xrefHeader +
            "stream\n" +
            Encoding.Latin1.GetString(raw) +
            "\nendstream\nendobj\n" +
            $"startxref\n{xrefObjectOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.Latin1.GetBytes(pdf)), leaveOpen: false);

        Assert.Equal(2, reader.Keys.Count);
        Assert.True(reader.Trailer.TryGetValue("Root", out var root));
        Assert.Equal(1, Assert.IsType<CosIndirectReference>(root).ObjectNumber);

        var objectValue = reader.Resolve(new CosKey(1, 0));
        var indirect = Assert.IsType<CosIndirectObject>(objectValue);
        var dictionary = Assert.IsType<CosDictionary>(indirect.Value);
        Assert.True(dictionary.TryGetValue("Name", out var name));
        Assert.Equal("Example", Assert.IsType<CosName>(name).Text);
    }

    [Fact]
    public void CompressedObjectStreamResolvesIndirectObject()
    {
        var prefix = "%PDF-1.7\n";
        var objectStreamBody = "<< /Name /Example >>";
        var objectStreamHeader = "1 0 ";
        var objectStreamData = objectStreamHeader + objectStreamBody;
        var objectStream =
            "5 0 obj\n<< /Type /ObjStm /N 1 /First 4 /Length " +
            Encoding.Latin1.GetByteCount(objectStreamData) + " >>\nstream\n" +
            objectStreamData + "\nendstream\nendobj\n";
        var objectStreamOffset = Encoding.ASCII.GetByteCount(prefix);
        var xrefStreamOffset = objectStreamOffset + Encoding.ASCII.GetByteCount(objectStream);
        var xrefHeader =
            "6 0 obj\n<< /Type /XRef /Size 7 /Root 1 0 R /W [1 4 2] " +
            "/Index [0 2 5 2] /Length 28 >>\n";

        var raw = new byte[28];
        raw[0] = 0;
        raw[5] = 255;
        raw[6] = 255;
        raw[7] = 2;
        raw[8] = 0;
        raw[9] = 0;
        raw[10] = 0;
        raw[11] = 5;
        raw[12] = 0;
        raw[13] = 0;
        raw[14] = 1;
        raw[15] = (byte)(objectStreamOffset >> 24);
        raw[16] = (byte)(objectStreamOffset >> 16);
        raw[17] = (byte)(objectStreamOffset >> 8);
        raw[18] = (byte)objectStreamOffset;
        raw[19] = 0;
        raw[20] = 0;
        raw[21] = 1;
        raw[22] = (byte)(xrefStreamOffset >> 24);
        raw[23] = (byte)(xrefStreamOffset >> 16);
        raw[24] = (byte)(xrefStreamOffset >> 8);
        raw[25] = (byte)xrefStreamOffset;
        raw[26] = 0;
        raw[27] = 0;

        var pdf = prefix + objectStream +
            xrefHeader + "stream\n" + Encoding.Latin1.GetString(raw) +
            "\nendstream\nendobj\n" +
            $"startxref\n{xrefStreamOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.Latin1.GetBytes(pdf)), leaveOpen: false);

        var streamValue = reader.Resolve(new CosKey(5, 0));
        var streamIndirect = Assert.IsType<CosIndirectObject>(streamValue);
        Assert.IsType<CosStream>(streamIndirect.Value);
        var objectValue = reader.Resolve(new CosKey(1, 0));
        var indirect = Assert.IsType<CosIndirectObject>(objectValue);
        var dictionary = Assert.IsType<CosDictionary>(indirect.Value);
        Assert.True(dictionary.TryGetValue("Name", out var name));
        Assert.Equal("Example", Assert.IsType<CosName>(name).Text);
    }

    [Fact]
    public void IncrementalRevisionsMergeOldAndNewObjects()
    {
        var prefix = "%PDF-1.7\n";
        var objectOne = "1 0 obj\n<< /Name /Old >>\nendobj\n";
        var firstObjectOffset = Encoding.ASCII.GetByteCount(prefix);
        var firstXrefOffset = firstObjectOffset + Encoding.ASCII.GetByteCount(objectOne);
        var first =
            prefix +
            objectOne +
            "xref\n0 2\n" +
            "0000000000 65535 f \n" +
            $"{firstObjectOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 2 /Root 1 0 R >>\n" +
            $"startxref\n{firstXrefOffset}\n%%EOF\n";

        var secondObject = "2 0 obj\n<< /Name /New >>\nendobj\n";
        var secondObjectOffset = Encoding.ASCII.GetByteCount(first) + Encoding.ASCII.GetByteCount(secondObject) -
            Encoding.ASCII.GetByteCount(secondObject);
        secondObjectOffset = Encoding.ASCII.GetByteCount(first);
        var secondXrefOffset = secondObjectOffset + Encoding.ASCII.GetByteCount(secondObject);
        var pdf =
            first +
            secondObject +
            "xref\n0 3\n" +
            "0000000000 65535 f \n" +
            $"{firstObjectOffset:0000000000} 00000 n \n" +
            $"{secondObjectOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 3 /Root 1 0 R /Prev " +
            $"{firstXrefOffset} >>\n" +
            $"startxref\n{secondXrefOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);

        Assert.Equal(3, reader.Keys.Count);
        var oldObject = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(1, 0)));
        var newObject = Assert.IsType<CosIndirectObject>(reader.Resolve(new CosKey(2, 0)));
        Assert.True(((CosDictionary)oldObject.Value).TryGetValue("Name", out var oldName));
        Assert.True(((CosDictionary)newObject.Value).TryGetValue("Name", out var newName));
        Assert.Equal("Old", Assert.IsType<CosName>(oldName).Text);
        Assert.Equal("New", Assert.IsType<CosName>(newName).Text);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void StandardSecurityRejectsUnsupportedPasswordData(int revision)
    {
        var encryption = new CosDictionary();
        encryption.Set("Filter", new CosName("Standard"u8.ToArray()));
        encryption.Set("R", new CosInteger(revision));
        encryption.Set("V", new CosInteger(revision == 2 ? 1 : 2));
        encryption.Set("O", new CosString(new byte[32], false, true, 0));
        encryption.Set("U", new CosString(new byte[32], false, true, 0));
        encryption.Set("P", new CosInteger(-4));
        if (revision != 2)
            encryption.Set("Length", new CosInteger(128));

        var id = new CosArray();
        id.Add(new CosString(new byte[16], false, true, 0));

        Assert.Throws<InvalidDataException>(() =>
            StandardPdfSecurityHandler.Authenticate(encryption, id, "wrong-password"));
    }

    [Theory]
    [InlineData("<< /Encrypt << /Filter /Standard >> /Root 1 0 R >>", true)]
    [InlineData("<< /Encrypt null /Root 1 0 R >>", true)]
    [InlineData("<< /Encrypt 12 0 R /Root 1 0 R >>", true)]
    [InlineData("<< /Root 1 0 R >>", false)]
    public void EncryptionStateIsExplicit(string trailer, bool encrypted)
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog >>\nendobj\n";
        var pdf = prefix + catalog;
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf);
        pdf += "xref\n0 2\n" +
            "0000000000 65535 f \n" +
            $"{Encoding.ASCII.GetByteCount(prefix):0000000000} 00000 n \n" +
            $"trailer\n{trailer}\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        using var reader = PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);
        Assert.Equal(encrypted, reader.IsEncrypted);
        Assert.Equal(!encrypted, string.IsNullOrEmpty(reader.EncryptionError));
        if (encrypted)
            Assert.False(string.IsNullOrEmpty(reader.EncryptionError));
    }

    [Fact]
    public void CrossReferenceLoopIsRejected()
    {
        var prefix = "%PDF-1.7\n";
        var xrefOffset = Encoding.ASCII.GetByteCount(prefix);
        var pdf = "%PDF-1.7\n" +
            "xref\n0 1\n0000000000 65535 f \n" +
            $"trailer\n<< /Size 1 /Prev {xrefOffset} >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        var exception = Assert.Throws<IOException>(() =>
            PdfDocumentReader.Open(new MemoryStream(Encoding.ASCII.GetBytes(pdf))));
        Assert.Contains("loop", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AsciiHexFilterDecodesWhitespaceAndOddNibble()
    {
        var data = Encoding.ASCII.GetBytes("41 0A");
        var decoded = PdfStreamFilterService.DecodeAsciiHex(data);
        Assert.Equal(new byte[] { 0x41, 0x0a }, decoded);
    }

    [Fact]
    public void Ascii85FilterDecodesKnownGroup()
    {
        var decoded = PdfStreamFilterService.DecodeAscii85(Encoding.ASCII.GetBytes("z"));
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, decoded);
    }

    [Fact]
    public void RunLengthFilterHandlesLiteralAndRepeatRuns()
    {
        var encoded = new byte[] { 2, (byte)'A', (byte)'B', (byte)'C', 254, (byte)'Z', 128 };
        var decoded = PdfStreamFilterService.DecodeRunLength(encoded);
        Assert.Equal(Encoding.ASCII.GetBytes("ABCZZZ"), decoded);
    }

    [Fact]
    public void FlateFilterRoundTripsContent()
    {
        var original = Encoding.ASCII.GetBytes("verapdf flate test");
        using var input = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(input, System.IO.Compression.CompressionLevel.SmallestSize, true))
        {
            zlib.Write(original);
        }
        var encoded = input.ToArray();

        Assert.Equal(original, new PdfStreamFilterService().DecodeFlate(encoded));
    }

    [Fact]
    public void PngPredictorDecodesSubRows()
    {
        var parameters = new CosDictionary();
        parameters.Set("Predictor", new CosInteger(11));
        parameters.Set("Colors", new CosInteger(1));
        parameters.Set("BitsPerComponent", new CosInteger(8));
        parameters.Set("Columns", new CosInteger(3));

        var streamParameters = new CosDictionary();
        streamParameters.Set("DecodeParms", parameters);
        var stream = new CosStream(streamParameters, new byte[] { 1, 10, 20, 30 });
        var decoded = new PdfStreamFilterService().Decode(stream);

        Assert.Equal(new byte[] { 10, 30, 60 }, decoded);
    }

    [Fact]
    public void DecodedStreamLimitIsRejected()
    {
        var streamParameters = new CosDictionary();
        var stream = new CosStream(streamParameters, new byte[] { 1, 2, 3, 4, 5 });
        var service = new PdfStreamFilterService(new PdfStreamDecodeOptions
        {
            MaximumDecodedBytes = 4
        });

        Assert.Throws<PdfResourceLimitExceededException>(() => service.Decode(stream));
    }

    [Fact]
    public void PdfDocumentExposesCatalogPagesResourcesAndContents()
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /Metadata 6 0 R >>\nendobj\n";
        var pageTree = "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] /Resources 4 0 R >>\nendobj\n";
        var page = "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 5 0 R /Annots [7 0 R] >>\nendobj\n";
        var resources = "4 0 obj\n<< /Font << /F1 8 0 R >> /XObject << /Im1 9 0 R >> /ColorSpace << /CS1 10 0 R >> >>\nendobj\n";
        var contents = "5 0 obj\n<< /Length 12 >>\nstream\nHello World!\nendstream\nendobj\n";
        var metadata = "6 0 obj\n<< /Type /Metadata /Subtype /XML /Length 6 >>\nstream\n<xml/>\nendstream\nendobj\n";
        var annotation = "7 0 obj\n<< /Type /Annot /Subtype /Text /Contents (Note) >>\nendobj\n";
        var font = "8 0 obj\n<< /Type /Font /Subtype /Type1 >>\nendobj\n";
        var image = "9 0 obj\n<< /Type /XObject /Subtype /Image /Length 0 >>\nstream\n\nendstream\nendobj\n";
        var color = "10 0 obj\n[/ICCBased 11 0 R]\nendobj\n";
        var profile = "11 0 obj\n<< /N 3 >>\nendobj\n";

        var sections = new[] { catalog, pageTree, page, resources, contents, metadata, annotation, font, image, color, profile };
        var offsets = new long[12];
        var position = Encoding.ASCII.GetByteCount(prefix);
        for (var i = 0; i < sections.Length; i++)
        {
            offsets[i + 1] = position;
            position += Encoding.ASCII.GetByteCount(sections[i]);
        }

        var pdf = prefix + string.Concat(sections);
        var xrefOffset = position;
        pdf += "xref\n0 12\n" +
            "0000000000 65535 f \n";
        for (var i = 1; i <= 11; i++)
        {
            pdf += $"{offsets[i]:0000000000} 00000 n \n";
        }
        pdf += "trailer\n<< /Size 12 /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);

        Assert.Equal(1, document.PageCount);
        var pageObject = document.GetPage(0);
        Assert.Equal(new double[] { 0, 0, 612, 792 }, pageObject.GetMediaBox(document));
        Assert.Equal(new double[] { 0, 0, 612, 792 }, pageObject.GetCropBox(document));

        var resourcesObject = pageObject.GetResources(document);
        Assert.NotNull(resourcesObject);
        Assert.Contains("F1", resourcesObject.GetFontNames());
        Assert.Contains("Im1", resourcesObject.GetXObjectNames());
        Assert.Contains("CS1", resourcesObject.GetColorSpaceNames());

        var content = Assert.Single(pageObject.GetContents(document));
        Assert.Equal("Hello World!", Encoding.ASCII.GetString(content.GetDecodedData()));
        Assert.Single(pageObject.GetAnnotations(document));

        var metadataObject = document.Catalog.Metadata(document);
        Assert.NotNull(metadataObject);
        Assert.Equal("<xml/>", Encoding.ASCII.GetString(metadataObject.GetDecodedData()));
    }

    [Fact]
    public void PageTreeCycleIsRejected()
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pageTree = "2 0 obj\n<< /Type /Pages /Kids [2 0 R] /Count 1 >>\nendobj\n";
        var pdf = prefix + catalog + pageTree;
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf);
        pdf += "xref\n0 3\n" +
            "0000000000 65535 f \n" +
            $"{Encoding.ASCII.GetByteCount(prefix):0000000000} 00000 n \n" +
            $"{Encoding.ASCII.GetByteCount(prefix + catalog):0000000000} 00000 n \n" +
            "trailer\n<< /Size 3 /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        var document = PdfDocument.Open(new MemoryStream(Encoding.ASCII.GetBytes(pdf)));
        Assert.Throws<IOException>(() => document.Pages);
        document.Dispose();
    }

    [Fact]
    public void PdfDocumentFullRewriteReopens()
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pages = "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>\nendobj\n";
        var page = "3 0 obj\n<< /Type /Page /Parent 2 0 R >>\nendobj\n";
        var catalogOffset = Encoding.ASCII.GetByteCount(prefix);
        var pagesOffset = catalogOffset + Encoding.ASCII.GetByteCount(catalog);
        var pageOffset = pagesOffset + Encoding.ASCII.GetByteCount(pages);
        var xrefOffset = pageOffset + Encoding.ASCII.GetByteCount(page);
        var pdf = prefix + catalog + pages + page +
            "xref\n0 4\n" +
            "0000000000 65535 f \n" +
            $"{catalogOffset:0000000000} 00000 n \n" +
            $"{pagesOffset:0000000000} 00000 n \n" +
            $"{pageOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 4 /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";

        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(pdf)), leaveOpen: false);
        using var saved = new MemoryStream();
        document.SaveAs(saved);
        saved.Position = 0;

        using var reopened = PdfDocument.Open(saved, leaveOpen: true);
        Assert.Equal(1, reopened.PageCount);
        Assert.Equal(new double[] { 0, 0, 612, 792 },
            reopened.GetPage(0).GetMediaBox(reopened));
    }

    [Fact]
    public void CMapParserReadsCodeSpacesCidAndUnicodeMappings()
    {
        var text = Encoding.ASCII.GetBytes(
            "/WMode 1\n" +
            "2 begincodespacerange\n<00><FF>\n<20><20>\nendcodespacerange\n" +
            "2 beginbfchar\n<41><0041>\n<42><0042>\nendbfchar\n" +
            "1 beginbfrange\n<43><45><0043>\nendbfrange");
        var cmap = new CMapParser().Parse(text);

        Assert.Equal(1, cmap.WritingMode);
        Assert.Equal(2, cmap.CodeRanges.Count);
        Assert.Equal("A", cmap.ToUnicode(0x41));
        Assert.Equal("C", cmap.ToUnicode(0x43));
    }

    [Fact]
    public void StandardFontMetricsLoadsEmbeddedHelveticaAfm()
    {
        var metrics = StandardFontMetrics.Load("Helvetica");
        Assert.NotNull(metrics);
        Assert.Equal(278, metrics.Widths.GetValueOrDefault("space"));
        Assert.NotNull(StandardFontMetrics.Load("Helvetica-Bold"));
    }

    [Fact]
    public void TrueTypeParserReadsFormatFourCmap()
    {
        var font = new byte[160];
        font[4] = 0;
        font[5] = 1;
        Encoding.ASCII.GetBytes("cmap").CopyTo(font, 12);
        font[12 + 8] = 0;
        font[12 + 9] = 0;
        font[12 + 10] = 0;
        font[12 + 11] = 100;

        var offset = 100;
        font[offset] = 0;
        font[offset + 1] = 0;
        font[offset + 2] = 0;
        font[offset + 3] = 1;
        font[offset + 4] = 0;
        font[offset + 5] = 3;
        font[offset + 6] = 0;
        font[offset + 7] = 1;
        font[offset + 8] = 0;
        font[offset + 9] = 0;
        font[offset + 10] = 0;
        font[offset + 11] = 0;
        WriteUInt16(font, offset + 4, 3);
        WriteUInt16(font, offset + 6, 1);
        WriteUInt32(font, offset + 8, 12);

        var sub = offset + 12;
        WriteUInt16(font, sub, 4);
        WriteUInt16(font, sub + 2, 32);
        WriteUInt16(font, sub + 4, 0);
        WriteUInt16(font, sub + 6, 4);
        var end = sub + 14;
        WriteUInt16(font, end, 0x41);
        WriteUInt16(font, end + 2, 0x42);
        var start = end + 6;
        WriteUInt16(font, start, 0x41);
        WriteUInt16(font, start + 2, 0x42);
        var delta = start + 4;
        WriteUInt16(font, delta, 0);
        WriteUInt16(font, delta + 2, 1);

        var parsed = new TrueTypeFontInfo(font);
        Assert.Equal(0x41, parsed.CharacterToGlyph[0x41]);
    }

    private static byte[] PadPasswordForSecurityTest(string password)
    {
        var bytes = Encoding.Latin1.GetBytes(password);
        var padded = PaddingForSecurityTest();
        Array.Copy(bytes, padded, Math.Min(bytes.Length, 32));
        return padded;
    }

    private static byte[] PaddingForSecurityTest() =>
        [0x28, 0xbf, 0x4e, 0x5e, 0x4e, 0x75, 0x8a, 0x41,
         0x64, 0x00, 0x4e, 0x56, 0xff, 0xfa, 0x01, 0x08,
         0x2e, 0x2e, 0x00, 0xb6, 0xd0, 0x68, 0x3e, 0x80,
         0x2f, 0x0c, 0xa9, 0xfe, 0x64, 0x53, 0x69, 0x7a];

    private static byte[] LowOrderPermissions(int permissions)
    {
        var unsigned = unchecked((uint)permissions);
        return [(byte)unsigned, (byte)(unsigned >> 8), (byte)(unsigned >> 16), (byte)(unsigned >> 24)];
    }

    private static byte[] ComputeRevisionThreeOrFourFileKey(
        string password,
        byte[] owner,
        byte[] permissions,
        byte[] id,
        int length,
        bool encryptMetadata)
    {
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(PadPasswordForSecurityTest(password));
        md5.AppendData(owner);
        md5.AppendData(permissions);
        md5.AppendData(id);
        if (!encryptMetadata)
            md5.AppendData([0xff, 0xff, 0xff, 0xff]);
        var digest = md5.GetHashAndReset();
        var keyLength = length / 8;
        var key = digest[..keyLength];
        for (var index = 0; index < 50; index++)
            key = MD5.HashData(key)[..keyLength];
        return key;
    }

    private static byte[] ComputeRevisionThreeOrFourUserKey(byte[] fileKey, byte[] id)
    {
        var candidate = MD5.HashData(PaddingForSecurityTest().Concat(id).ToArray());
        candidate = Rc4ForTest(candidate, fileKey);
        for (var index = 1; index <= 20; index++)
            candidate = Rc4ForTest(candidate,
                fileKey.Select(value => (byte)(value ^ index)).ToArray());
        return candidate;
    }

    private static byte[] ComputeRc4ObjectKey(byte[] fileKey, CosKey objectKey)
    {
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(fileKey);
        md5.AppendData([
            (byte)objectKey.ObjectNumber,
            (byte)(objectKey.ObjectNumber >> 8),
            (byte)(objectKey.ObjectNumber >> 16),
            (byte)objectKey.Generation,
            (byte)(objectKey.Generation >> 8)
        ]);
        return md5.GetHashAndReset()[..Math.Min(fileKey.Length + 5, 16)];
    }

    private static byte[] ComputeAesObjectKey(byte[] fileKey, CosKey objectKey)
    {
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(fileKey);
        md5.AppendData([
            (byte)objectKey.ObjectNumber,
            (byte)(objectKey.ObjectNumber >> 8),
            (byte)(objectKey.ObjectNumber >> 16),
            (byte)objectKey.Generation,
            (byte)(objectKey.Generation >> 8)
        ]);
        md5.AppendData([0x73, 0x41, 0x6c, 0x54]);
        return md5.GetHashAndReset();
    }

    private static byte[] PadAesPkcs7(byte[] plaintext)
    {
        var padding = 16 - (plaintext.Length % 16);
        return plaintext.Concat(Enumerable.Repeat((byte)padding, padding)).ToArray();
    }

    private static string CreateEncryptedR2OrR3Pdf(
        int revision,
        int length,
        byte[] o,
        byte[] u,
        byte[] id,
        byte[] ciphertext)
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pages = "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n";
        var encrypt = $"4 0 obj\n<< /Filter /Standard /V {(revision == 2 ? 1 : 2)} " +
                      $"/R {revision} /Length {length} /P -4 " +
                      $"/O <{Convert.ToHexString(o).ToLowerInvariant()}> " +
                      $"/U <{Convert.ToHexString(u).ToLowerInvariant()}> >>\nendobj\n";
        var text = $"3 0 obj\n<{Convert.ToHexString(ciphertext).ToLowerInvariant()}>\nendobj\n";
        return CreateEncryptionFixture(prefix, catalog, pages, text, encrypt, id);
    }

    private static string CreateEncryptedR4AesPdf(
        byte[] o,
        byte[] u,
        byte[] id,
        byte[] ciphertext)
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pages = "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n";
        var encrypt = $"4 0 obj\n<< /Filter /Standard /V 4 /R 4 /Length 128 /P -4 " +
                      $"/O <{Convert.ToHexString(o).ToLowerInvariant()}> " +
                      $"/U <{Convert.ToHexString(u).ToLowerInvariant()}> " +
                      "/EncryptMetadata true /CF << /StdCF << /Type /CryptFilter /CFM /AESV2 /Length 16 >> >> " +
                      "/StmF /StdCF /StrF /StdCF >>\nendobj\n";
        var text = $"3 0 obj\n<{Convert.ToHexString(ciphertext).ToLowerInvariant()}>\nendobj\n";
        return CreateEncryptionFixture(prefix, catalog, pages, text, encrypt, id);
    }

    private static string CreateEncryptedAes256Pdf(
        int revision,
        string userPassword,
        string ownerPassword)
    {
        const int permissions = -4;
        var id = Enumerable.Range(0, 16).Select(index => (byte)(0x60 + index)).ToArray();
        var fileKey = Enumerable.Range(0, 32).Select(index => (byte)(0xa0 + index)).ToArray();
        var userValidationSalt = Enumerable.Range(0, 8).Select(index => (byte)(0x10 + index)).ToArray();
        var userKeySalt = Enumerable.Range(0, 8).Select(index => (byte)(0x20 + index)).ToArray();
        var ownerValidationSalt = Enumerable.Range(0, 8).Select(index => (byte)(0x30 + index)).ToArray();
        var ownerKeySalt = Enumerable.Range(0, 8).Select(index => (byte)(0x40 + index)).ToArray();
        var userHash = ComputeAes256PasswordHash(
            userPassword, userValidationSalt, [], revision);
        var user = userHash.Concat(userValidationSalt).Concat(userKeySalt).ToArray();
        var ownerHash = ComputeAes256PasswordHash(
            ownerPassword, ownerValidationSalt, user, revision);
        var owner = ownerHash.Concat(ownerValidationSalt).Concat(ownerKeySalt).ToArray();
        var userEncryptionKey = ComputeAes256PasswordHash(
            userPassword, userKeySalt, [], revision);
        var ownerEncryptionKey = ComputeAes256PasswordHash(
            ownerPassword, ownerKeySalt, user, revision);
        var userEncryptedKey = EncryptAesCbcNoPadding(fileKey, userEncryptionKey);
        var ownerEncryptedKey = EncryptAesCbcNoPadding(fileKey, ownerEncryptionKey);
        var permissionBytes = new byte[16];
        permissionBytes[0] = 0xfc;
        Array.Fill(permissionBytes, (byte)0xff, 1, 7);
        permissionBytes[8] = (byte)'T';
        "adb"u8.CopyTo(permissionBytes.AsSpan(9));
        using var aes = Aes.Create();
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        aes.Key = fileKey;
        using var permissionsEncryptor = aes.CreateEncryptor();
        var encryptedPermissions = permissionsEncryptor.TransformFinalBlock(
            permissionBytes, 0, permissionBytes.Length);

        var iv = Enumerable.Range(0, 16).Select(index => (byte)(0x50 + index)).ToArray();
        var objectCiphertext = EncryptAesCbcPkcs7(
            Encoding.ASCII.GetBytes("classified"), fileKey, iv);
        var ciphertext = iv.Concat(objectCiphertext).ToArray();
        var streamIv = Enumerable.Range(0, 16).Select(index => (byte)(0x70 + index)).ToArray();
        var streamCiphertext = streamIv.Concat(EncryptAesCbcPkcs7(
            Encoding.ASCII.GetBytes("stream-content"), fileKey, streamIv)).ToArray();
        var encryption = $"4 0 obj\n<< /Filter /Standard /V 5 /R {revision} /Length 256 /P {permissions} " +
                         $"/O <{Convert.ToHexString(owner).ToLowerInvariant()}> " +
                         $"/U <{Convert.ToHexString(user).ToLowerInvariant()}> " +
                         $"/OE <{Convert.ToHexString(ownerEncryptedKey).ToLowerInvariant()}> " +
                         $"/UE <{Convert.ToHexString(userEncryptedKey).ToLowerInvariant()}> " +
                         $"/Perms <{Convert.ToHexString(encryptedPermissions).ToLowerInvariant()}> " +
                         "/EncryptMetadata true " +
                         "/CF << /StdCF << /Type /CryptFilter /CFM /AESV3 /Length 32 >> >> " +
                         "/StmF /StdCF /StrF /StdCF >>\nendobj\n";
        var text = $"3 0 obj\n<{Convert.ToHexString(ciphertext).ToLowerInvariant()}>\nendobj\n";
        var stream = $"5 0 obj\n<< /Length {streamCiphertext.Length} >>\nstream\n" +
                     Encoding.Latin1.GetString(streamCiphertext) +
                     "\nendstream\nendobj\n";
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[6];
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n",
            text,
            encryption,
            stream
        };
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.Latin1.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }

        var xrefOffset = Encoding.Latin1.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 6\n0000000000 65535 f \n");
        for (var objectNumber = 1; objectNumber <= 5; objectNumber++)
            pdf.Append($"{offsets[objectNumber]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 6 /Root 1 0 R /Encrypt 4 0 R ");
        pdf.Append($"/ID [<{Convert.ToHexString(id).ToLowerInvariant()}> ");
        pdf.Append($"<{Convert.ToHexString(id).ToLowerInvariant()}>] >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static byte[] ComputeAes256PasswordHash(
        string password,
        byte[] salt,
        byte[] userKey,
        int revision)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        var initial = passwordBytes.Concat(salt).Concat(userKey).ToArray();
        var hash = SHA256.HashData(initial);
        if (revision == 5)
            return hash;

        var round = 0;
        while (true)
        {
            var repeated = new byte[(passwordBytes.Length + hash.Length + userKey.Length) * 64];
            var offset = 0;
            for (var index = 0; index < 64; index++)
            {
                passwordBytes.CopyTo(repeated, offset);
                offset += passwordBytes.Length;
                hash.CopyTo(repeated, offset);
                offset += hash.Length;
                userKey.CopyTo(repeated, offset);
                offset += userKey.Length;
            }

            using var aes = Aes.Create();
            aes.Key = hash[..16];
            var encrypted = aes.EncryptCbc(
                repeated, hash.AsSpan(16, 16), PaddingMode.None);
            var remainder = 0;
            foreach (var value in encrypted.AsSpan(0, 16))
                remainder = (remainder * 256 + value) % 3;
            hash = remainder switch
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

    private static byte[] EncryptAesCbcNoPadding(byte[] plaintext, byte[] key)
    {
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = new byte[16];
        using var encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);
    }

    private static byte[] EncryptAesCbcPkcs7(byte[] plaintext, byte[] key, byte[] iv)
    {
        var padding = 16 - plaintext.Length % 16;
        var padded = plaintext.Concat(Enumerable.Repeat((byte)padding, padding)).ToArray();
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = iv;
        using var encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(padded, 0, padded.Length);
    }

    private static string CreateEncryptionFixture(
        string prefix,
        string catalog,
        string pages,
        string text,
        string encrypt,
        byte[] id)
    {
        var pdf = new StringBuilder(prefix);
        var offsets = new long[5];
        offsets[1] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(catalog);
        offsets[2] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(pages);
        offsets[3] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(text);
        offsets[4] = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(encrypt);
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 5\n0000000000 65535 f \n");
        for (var objectNumber = 1; objectNumber <= 4; objectNumber++)
            pdf.Append($"{offsets[objectNumber]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 5 /Root 1 0 R ");
        pdf.Append($"/Encrypt 4 0 R /ID [<{Convert.ToHexString(id).ToLowerInvariant()}> ");
        pdf.Append($"<{Convert.ToHexString(id).ToLowerInvariant()}>] >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string GetPhase2FixturePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Phase2", fileName);

    private static string GetStreamText(PdfDocumentReader reader, int objectNumber)
    {
        var indirect = Assert.IsType<CosIndirectObject>(
            reader.Resolve(new CosKey(objectNumber, 0)));
        var stream = Assert.IsType<CosStream>(indirect.Value);
        return Encoding.ASCII.GetString(stream.RawData);
    }

    private static byte[] Rc4ForTest(byte[] data, byte[] key)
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

    private static void WriteUInt16(byte[] data, int offset, int value)
    {
        data[offset] = (byte)(value >> 8);
        data[offset + 1] = (byte)value;
    }

    private static void WriteUInt32(byte[] data, int offset, int value)
    {
        data[offset] = (byte)(value >> 24);
        data[offset + 1] = (byte)(value >> 16);
        data[offset + 2] = (byte)(value >> 8);
        data[offset + 3] = (byte)value;
    }
}
