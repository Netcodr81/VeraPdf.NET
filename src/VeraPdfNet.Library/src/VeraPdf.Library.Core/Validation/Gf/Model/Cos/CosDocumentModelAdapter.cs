using VeraPdf.Model;
using VeraPdf.Model.CosLayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;

namespace VeraPdf.Library.Validation.Gf.Model.Cos;

public sealed class CosDocumentModelAdapter : GenericModelObject, ICosDocument
{
    private readonly PdfDocumentReader _reader;
    private readonly byte[] _bytes;

    private CosDocumentModelAdapter(PdfDocumentReader reader, byte[] bytes) : base("CosDocument")
    {
        _reader = reader;
        _bytes = bytes;
    }

    public static ICosDocument FromPdf(PdfDocumentReader reader, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(bytes);
        return new CosDocumentModelAdapter(reader, bytes);
    }

    public long? GetnrIndirects() => _reader.Keys.Count;
    public double? GetheaderVersion() => _reader.PdfVersion;
    public bool? GetisOptionalContentPresent()
    {
        if (!_reader.Trailer.TryGetValue("Root", out var root))
            return false;
        var catalog = _reader.ResolveDictionary(root);
        return catalog?.TryGetValue("OCProperties", out _) == true;
    }
    public long? GetpostEOFDataSize()
    {
        var latin = System.Text.Encoding.Latin1.GetString(_bytes);
        var eof = latin.LastIndexOf("%%EOF", StringComparison.Ordinal);
        if (eof < 0) return null;
        var after = eof + 5;
        if (after < _bytes.Length && _bytes[after] is (byte)'\r' or (byte)'\n')
        {
            after++;
            if (after < _bytes.Length && _bytes[after] is (byte)'\r')
                after++;
            else if (after < _bytes.Length && _bytes[after] is (byte)'\n')
                after++;
        }
        return _bytes.Length - after;
    }
    public string? GetfirstPageID() => null;
    public string? GetlastID() => GetIdValue(_reader.Trailer);
    public string? GetfirstPageIDValue() => null;
    public string? GetlastIDValue() => GetIdValue(_reader.Trailer);
    public bool? GetisLinearized() => false;
    public long? GetheaderOffset()
    {
        var index = System.Text.Encoding.Latin1.GetString(_bytes).IndexOf("%PDF-", StringComparison.Ordinal);
        return index >= 0 ? index : null;
    }
    public string? Getheader()
    {
        var offset = GetheaderOffset();
        if (offset is not long start || start >= _bytes.Length)
            return null;
        var end = Array.IndexOf(_bytes, (byte)'\n', (int)start);
        if (end < 0) end = _bytes.Length;
        if (end > start && _bytes[end - 1] == '\r') end--;
        return System.Text.Encoding.Latin1.GetString(_bytes, (int)start, end - (int)start);
    }
    public long? GetheaderByte1() => GetBinaryByte(1);
    public long? GetheaderByte2() => GetBinaryByte(2);
    public long? GetheaderByte3() => GetBinaryByte(3);
    public long? GetheaderByte4() => GetBinaryByte(4);
    public bool? GetMarked()
    {
        var markInfo = GetCatalogDictionary()?.Entries.TryGetValue("MarkInfo", out var value) == true
            ? _reader.ResolveDictionary(value)
            : null;
        return GetBoolean(markInfo, "Marked") ?? false;
    }
    public string? GetRequirements()
    {
        var catalog = GetCatalogDictionary();
        if (catalog is null ||
            !catalog.TryGetValue("Requirements", out var requirementsValue))
            return null;
        var requirements = _reader.ResolveReference(requirementsValue) as CosArray;
        if (requirements is null)
            return null;
        var names = new List<string>();
        foreach (var item in requirements.Values)
        {
            var dictionary = _reader.ResolveDictionary(item);
            if (dictionary is null)
                continue;
            var nameValue = GetDictionaryValue(dictionary, "S");
            if (nameValue is null)
                continue;
            var name = _reader.ResolveReference(nameValue);
            if (name is CosName cosName)
                names.Add(cosName.Text);
        }
        return names.Count == 0 ? "" : string.Join(" ", names);
    }
    public bool? GetNeedsRendering()
    {
        var catalog = GetCatalogDictionary();
        if (catalog is null)
            return false;
        return GetBoolean(catalog, "NeedsRendering") ?? false;
    }
    public bool? GetcontainsEmbeddedFiles()
    {
        var catalog = GetCatalogDictionary();
        if (catalog is null ||
            !catalog.TryGetValue("Names", out var namesValue))
            return false;
        var names = _reader.ResolveDictionary(namesValue);
        return names?.TryGetValue("EmbeddedFiles", out _) == true;
    }
    public bool? GetSuspects()
    {
        var markInfo = GetCatalogDictionary()?.Entries.TryGetValue("MarkInfo", out var value) == true
            ? _reader.ResolveDictionary(value)
            : null;
        return GetBoolean(markInfo, "Suspects") ?? false;
    }
    public bool? GetDisplayDocTitle()
    {
        var catalog = GetCatalogDictionary();
        if (catalog is null ||
            !catalog.TryGetValue("ViewerPreferences", out var preferencesValue))
            return false;
        var preferences = _reader.ResolveDictionary(preferencesValue);
        return GetBoolean(preferences, "DisplayDocTitle") ?? false;
    }
    public bool? GetcontainsInfo() => _reader.Trailer.TryGetValue("Info", out _);
    public bool? GetcontainsPieceInfo()
    {
        if (!_reader.Trailer.TryGetValue("Root", out var root))
            return false;
        return _reader.ResolveDictionary(root)?.TryGetValue("PieceInfo", out _) == true;
    }
    public string? GetMarkInfo()
    {
        var markInfo = GetCatalogDictionary()?.Entries.TryGetValue("MarkInfo", out var value) == true
            ? _reader.ResolveDictionary(value)
            : null;
        return markInfo is null ? null : string.Join("&", markInfo.Entries.Keys);
    }
    public string? GetViewerPreferences()
    {
        var catalog = GetCatalogDictionary();
        if (catalog is null ||
            !catalog.TryGetValue("ViewerPreferences", out var preferencesValue))
            return null;
        var preferences = _reader.ResolveDictionary(preferencesValue);
        return preferences is null ? null : string.Join("&", preferences.Entries.Keys);
    }

    private CosDictionary? GetCatalogDictionary()
    {
        if (!_reader.Trailer.TryGetValue("Root", out var root))
            return null;
        return _reader.ResolveDictionary(root);
    }

    private bool? GetBoolean(CosDictionary? dictionary, string name)
    {
        if (dictionary is null ||
            !dictionary.TryGetValue(name, out var value))
            return null;
        return _reader.ResolveReference(value) is CosBoolean boolean
            ? boolean.Value
            : null;
    }

    private static CosValue? GetDictionaryValue(CosDictionary dictionary, string name)
    {
        return dictionary.TryGetValue(name, out var value) ? value : null;
    }

    private long? GetBinaryByte(int offset)
    {
        var header = Getheader();
        if (header is null)
            return null;
        var commentStart = header.IndexOf('\n');
        var byteOffset = commentStart >= 0 ? commentStart + offset : header.Length + offset;
        return byteOffset >= 0 && byteOffset < _bytes.Length ? _bytes[byteOffset] : null;
    }

    private static string? GetIdValue(CosDictionary trailer)
    {
        if (!trailer.TryGetValue("ID", out var id))
            return null;
        var resolved = id;
        if (resolved is CosArray array && array.Values.Count > 0)
            resolved = array.Values[0];
        return resolved is CosString value
            ? Convert.ToHexString(value.Value)
            : null;
    }
}
