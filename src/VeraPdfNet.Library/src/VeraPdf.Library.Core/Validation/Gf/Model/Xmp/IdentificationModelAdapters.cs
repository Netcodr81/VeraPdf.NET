using VeraPdf.Library.Xmp;
using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Model.XMPLayer;

namespace VeraPdf.Library.Validation.Gf.Model.Xmp;

public sealed class PdfaIdentificationModelAdapter : GenericModelObject, IPDFAIdentification
{
    private const string PdfaIdNamespace = "http://www.aiim.org/pdfa/ns/id/";
    private readonly XmpPacket? _packet;

    private PdfaIdentificationModelAdapter(XmpPacket? packet) : base("PDFAIdentification")
    {
        _packet = packet;
    }

    public static IPDFAIdentification FromPacket(XmpPacket? packet) =>
        new PdfaIdentificationModelAdapter(packet);

    public long? Getpart()
    {
        var value = GetProperty("part")?.Value;
        return long.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    public string? Getconformance() => GetProperty("conformance")?.Value;
    public string? Getrev() => GetProperty("rev")?.Value;
    public string? GetpartPrefix() => GetProperty("part")?.Prefix;
    public string? GetconformancePrefix() => GetProperty("conformance")?.Prefix;
    public string? GetamdPrefix() => GetProperty("amd")?.Prefix;
    public string? GetcorrPrefix() => GetProperty("corr")?.Prefix;
    public string? GetrevPrefix() => GetProperty("rev")?.Prefix;

    private XmpNode? GetProperty(string name) =>
        _packet?.GetProperty(PdfaIdNamespace, name);

    public override string? GetID() => "PDFAIdentification";
}

public sealed class PdfuaIdentificationModelAdapter : GenericModelObject, IPDFUAIdentification
{
    private const string PdfuaIdNamespace = "http://www.aiim.org/pdfua/ns/id/";
    private readonly XmpPacket? _packet;

    private PdfuaIdentificationModelAdapter(XmpPacket? packet) : base("PDFUAIdentification")
    {
        _packet = packet;
    }

    public static IPDFUAIdentification FromPacket(XmpPacket? packet) =>
        new PdfuaIdentificationModelAdapter(packet);

    public long? Getpart()
    {
        var value = GetProperty("part")?.Value;
        return long.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    public string? Getrev() => GetProperty("rev")?.Value;
    public string? GetpartPrefix() => GetProperty("part")?.Prefix;
    public string? GetamdPrefix() => GetProperty("amd")?.Prefix;
    public string? GetcorrPrefix() => GetProperty("corr")?.Prefix;
    public string? GetrevPrefix() => GetProperty("rev")?.Prefix;

    private XmpNode? GetProperty(string name) =>
        _packet?.GetProperty(PdfuaIdNamespace, name);

    public override string? GetID() => "PDFUAIdentification";
}
