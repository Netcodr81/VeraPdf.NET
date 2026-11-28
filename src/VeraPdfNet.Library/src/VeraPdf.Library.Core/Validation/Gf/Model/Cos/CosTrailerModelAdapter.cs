using VeraPdf.Model;
using VeraPdf.Model.CosLayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Model.BaseLayer;

namespace VeraPdf.Library.Validation.Gf.Model.Cos;

public sealed class CosTrailerModelAdapter : GenericModelObject, ICosTrailer
{
    private readonly CosDictionary _trailer;
    private readonly PdfDocumentReader? _reader;

    private CosTrailerModelAdapter(CosDictionary trailer, PdfDocumentReader? reader)
        : base("CosTrailer")
    {
        _trailer = trailer;
        _reader = reader;
    }

    public static ICosTrailer FromParserValue(CosDictionary trailer, PdfDocumentReader? reader = null)
    {
        ArgumentNullException.ThrowIfNull(trailer);
        return new CosTrailerModelAdapter(trailer, reader);
    }

    public bool? GetisEncrypted()
    {
        return _reader?.IsEncrypted
            ?? (_trailer.TryGetValue("Encrypt", out var value) &&
                value is not CosNull);
    }

    public long? Getsize() => _trailer.Entries.Count;
    public string? GetkeysString() => string.Join("&", _trailer.Entries.Keys);

    public override IReadOnlyList<IModelObject> GetLinkedObjects(string linkName) =>
        linkName switch
        {
            "keys" => _trailer.Entries.Keys
                .Select(CosNameModelAdapter.FromInternalRepresentation)
                .Cast<IModelObject>()
                .ToArray(),
            "values" => _trailer.Entries.Values
                .Select(value => CosObjectModelAdapter.FromParserValue(value, _reader))
                .Cast<IModelObject>()
                .ToArray(),
            _ => base.GetLinkedObjects(linkName)
        };
}
