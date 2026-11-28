using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;

namespace VeraPdf.Library.Validation.Gf.Model.Pd;

public sealed class PdGenericModelAdapter : GenericModelObject, IModelPropertyProvider
{
    private readonly IReadOnlyDictionary<string, CosValue> _values;
    private readonly PdfDocumentReader? _reader;

    public PdGenericModelAdapter(
        string objectType,
        CosDictionary dictionary,
        PdfDocumentReader? reader)
        : base(objectType)
    {
        _values = dictionary.Entries;
        _reader = reader;
    }

    public static bool IsKnownObjectType(string objectType)
    {
        try
        {
            _ = ModelHelper.GetDefinition(objectType);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public object? GetModelProperty(string name)
    {
        var candidates = new[]
        {
            name,
            name.StartsWith("is", StringComparison.Ordinal) ? name[2..] : name,
            name.StartsWith("contains", StringComparison.Ordinal) ? name[8..] : name,
            name.StartsWith("has", StringComparison.Ordinal) ? name[3..] : name
        };
        foreach (var candidate in candidates)
        {
            if (!_values.TryGetValue(candidate, out var value))
            {
                foreach (var entry in _values)
                    if (string.Equals(entry.Key, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        value = entry.Value;
                        break;
                    }
            }
            if (value is null)
                continue;
            var resolved = _reader is null ? value : _reader.ResolveReference(value);
            return resolved switch
            {
                CosBoolean boolean => boolean.Value,
                CosInteger integer => integer.Value,
                CosReal real => real.Value,
                CosName nameValue => nameValue.Text,
                CosString text => text.Text,
                CosArray array => array.Values
                    .Select(item => _reader is null ? item : _reader.ResolveReference(item))
                    .OfType<CosValue>()
                    .Select(item => (object?) (item switch
                    {
                        CosName nameItem => nameItem.Text,
                        CosString stringItem => stringItem.Text,
                        CosInteger integerItem => integerItem.Value,
                        CosReal realItem => realItem.Value,
                        CosBoolean booleanItem => booleanItem.Value,
                        CosNull => null,
                        _ => item
                    }))
                    .ToArray(),
                CosNull => null,
                _ => null
            };
        }

        if (name.StartsWith("contains", StringComparison.Ordinal))
        {
            var key = name[8..];
            return _values.Keys.Any(entry =>
                string.Equals(entry, key, StringComparison.OrdinalIgnoreCase));
        }
        if (name.StartsWith("is", StringComparison.Ordinal))
        {
            var key = name[2..];
            if (_values.TryGetValue(key, out var value) &&
                (_reader?.ResolveReference(value) ?? value) is CosBoolean boolean)
                return boolean.Value;
        }
        return null;
    }
}
