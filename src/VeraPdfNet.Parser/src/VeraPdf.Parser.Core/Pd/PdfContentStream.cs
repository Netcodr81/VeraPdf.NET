using System.Text;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Parser;
using VeraPdf.Parser.Filters;
using VeraPdf.Parser.Io;

namespace VeraPdf.Parser.Pd;

public sealed class PdfContentStream
{
    private readonly CosStream _stream;

    public PdfContentStream(CosStream stream)
    {
        _stream = stream;
    }

    public byte[] GetDecodedData(PdfStreamDecodeOptions? options = null) =>
        new PdfStreamFilterService(options).Decode(_stream);

    public IReadOnlyList<PdfContentOperator> GetOperators(PdfStreamDecodeOptions? options = null)
    {
        var decoded = GetDecodedData(options);
        using var seekable = PdfSeekableStream.Create(new MemoryStream(decoded));
        var lexer = new PdfLexer(seekable);
        var operands = new List<PdfContentOperand>();
        var operators = new List<PdfContentOperator>();
        while (true)
        {
            var token = lexer.NextToken();
            if (token.Type == PdfTokenType.EndOfFile)
                break;
            if (token.Type == PdfTokenType.Keyword)
            {
                var name = Encoding.Latin1.GetString(token.Bytes ?? []);
                if (IsOperator(name))
                {
                    operators.Add(new PdfContentOperator(name,
                        operands.ToArray()));
                    operands.Clear();
                }
            }
            else
            {
                if (token.Type is PdfTokenType.LiteralString or PdfTokenType.HexString or
                    PdfTokenType.OpenArray or PdfTokenType.OpenDictionary)
                {
                    var value = new PdfCosParser(lexer).ParseValue(token);
                    operands.Add(PdfContentOperand.FromToken(token) with { Value = value });
                }
                else
                {
                    operands.Add(PdfContentOperand.FromToken(token));
                }
            }
        }
        return operators.AsReadOnly();
    }

    public IReadOnlyList<PdfInlineImage> GetInlineImages(PdfStreamDecodeOptions? options = null)
    {
        var decoded = GetDecodedData(options);
        var result = new List<PdfInlineImage>();
        var position = 0;
        while (position < decoded.Length)
        {
            var bi = FindKeyword(decoded, position, "BI");
            if (bi < 0)
                break;
            var id = FindKeyword(decoded, bi + 2, "ID");
            if (id < 0)
                break;
            var dataStart = SkipInlineWhitespace(decoded, id + 2);
            var ei = FindInlineEnd(decoded, dataStart);
            if (ei < 0)
                break;

            var parametersStart = SkipInlineWhitespace(decoded, bi + 2);
            var parametersLength = bi + 2 < id
                ? id - parametersStart
                : 0;
            if (parametersLength > 0)
            {
                var parameters = decoded.AsSpan(parametersStart, parametersLength).ToArray();
                using var source = PdfSeekableStream.Create(new MemoryStream(parameters));
                var parser = new PdfCosParser(source);
                var dictionary = new CosDictionary();
                while (!source.IsEndOfStream)
                {
                    var key = parser.NextValue();
                    if (key is CosEndMarker)
                        break;
                    if (key is not CosName name)
                        break;
                    var value = parser.NextValue();
                    if (value is CosEndMarker)
                        break;
                    dictionary.Set(ExpandInlineName(name.Text), value);
                }
                var dataEnd = ei;
                if (dataEnd > dataStart &&
                    decoded[dataEnd - 1] is (byte)'\r' or (byte)'\n')
                    dataEnd--;
                var raw = decoded[dataStart..dataEnd];
                result.Add(new PdfInlineImage(dictionary, raw));
            }
            position = ei + 2;
        }
        return result.AsReadOnly();
    }

    private static int FindKeyword(byte[] data, int start, string keyword)
    {
        var token = Encoding.Latin1.GetBytes(keyword);
        for (var index = start; index <= data.Length - token.Length; index++)
        {
            if (!data.AsSpan(index, token.Length).SequenceEqual(token))
                continue;
            var before = index == 0 || IsInlineWhitespace(data[index - 1]) || IsInlineDelimiter(data[index - 1]);
            var afterIndex = index + token.Length;
            var after = afterIndex == data.Length || IsInlineWhitespace(data[afterIndex]) || IsInlineDelimiter(data[afterIndex]);
            if (before && after)
                return index;
        }
        return -1;
    }

    private static int FindInlineEnd(byte[] data, int start)
    {
        for (var index = start; index <= data.Length - 2; index++)
        {
            if (data[index] == 'E' && data[index + 1] == 'I')
            {
                var before = index == 0 || IsInlineWhitespace(data[index - 1]) || data[index - 1] == 0;
                var afterIndex = index + 2;
                var after = afterIndex == data.Length ||
                            IsInlineWhitespace(data[afterIndex]) ||
                            IsInlineDelimiter(data[afterIndex]);
                if (before && after)
                    return index;
            }
        }
        return -1;
    }

    private static int SkipInlineWhitespace(byte[] data, int position)
    {
        while (position < data.Length && IsInlineWhitespace(data[position]))
            position++;
        return position;
    }

    private static bool IsInlineWhitespace(byte value) =>
        value is 0 or 9 or 10 or 12 or 13 or 32;

    private static bool IsInlineDelimiter(byte value) =>
        value is (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or
                  (byte)'[' or (byte)']' or (byte)'{' or (byte)'}' or
                  (byte)'/' or (byte)'%';

    private static string ExpandInlineName(string name) =>
        name switch
        {
            "W" => "Width",
            "H" => "Height",
            "BPC" => "BitsPerComponent",
            "CS" => "ColorSpace",
            "I" => "Interpolate",
            "F" => "Filter",
            "DP" => "DecodeParms",
            "IM" => "ImageMask",
            _ => name
        };

    private static bool IsOperator(string name) =>
        name is "BT" or "ET" or "BMC" or "BDC" or "EMC" or "Tj" or "TJ" or "'" or "\"" or
        "Tf" or "Td" or "TD" or "Tm" or "Tc" or "Tw" or "Tz" or "TL" or "Tr" or
        "q" or "Q" or "cm" or "re" or "S" or "s" or "f" or "F" or "f*" or "B" or "B*" or
        "b" or "b*" or "W" or "W*" or "n" or "h" or "m" or "l" or "c" or "v" or "y" or
        "d" or "J" or "j" or "w" or "M" or "ri" or "gs" or "cs" or "CS" or "sc" or "SC" or
        "scn" or "SCN" or "g" or "G" or "rg" or "RG" or "k" or "K" or "sh" or "BI" or "ID" or "EI" or
        "Do";
}

public sealed record PdfContentOperator(
    string Name,
    IReadOnlyList<PdfContentOperand> Operands);

public sealed record PdfInlineImage(
    CosDictionary Dictionary,
    byte[] RawData);

public sealed record PdfContentOperand(
    PdfTokenType Type,
    string? Text,
    long? Integer,
    double? Real)
{
    public CosValue? Value { get; init; }

    public static PdfContentOperand FromToken(PdfToken token) =>
        token.Type switch
        {
            PdfTokenType.Integer => new PdfContentOperand(
                token.Type,
                null,
                token.IntegerValue,
                null),
            PdfTokenType.Real => new PdfContentOperand(
                token.Type,
                null,
                null,
                token.RealValue),
            PdfTokenType.LiteralString => new PdfContentOperand(
                token.Type,
                PdfStringTextDecoder.GetString(token.Bytes ?? []),
                null,
                null),
            PdfTokenType.HexString => new PdfContentOperand(
                token.Type,
                PdfStringTextDecoder.GetString(token.Bytes ?? []),
                null,
                null),
            PdfTokenType.Name => new PdfContentOperand(
                token.Type,
                Encoding.Latin1.GetString(token.Bytes ?? []),
                null,
                null),
            PdfTokenType.OpenArray or PdfTokenType.CloseArray or
            PdfTokenType.OpenDictionary or PdfTokenType.CloseDictionary =>
                new PdfContentOperand(token.Type,
                    token.Type.ToString(),
                    null,
                    null),
            _ => new PdfContentOperand(token.Type, null, null, null)
        };
}
