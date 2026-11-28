using VeraPdf.Library.Xmp;
using VeraPdf.Parser;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Features;

public sealed record MetadataRepairOptions(
    bool AddMissingPacket = true,
    bool RemoveMalformedProperties = true,
    bool NormalizeDcLanguage = true);

public sealed record MetadataRepairResult(
    XmpPacket Packet,
    bool Changed,
    IReadOnlyList<string> AppliedRepairs);

public static class MetadataRepair
{
    public static MetadataRepairResult Repair(Stream source, MetadataRepairOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        options ??= new MetadataRepairOptions();
        XmpPacket packet;
        try
        {
            packet = XmpPacket.ParseDiscovered(source);
        }
        catch (NotSupportedException)
        {
            if (!options.AddMissingPacket)
                throw;
            packet = XmpPacket.Create();
        }
        catch (XmpException)
        {
            if (!options.AddMissingPacket)
                throw;
            packet = XmpPacket.Create();
        }

        var repairs = new List<string>();
        var changed = false;
        var registry = new XmpSchemaRegistry();
        const string dc = "http://purl.org/dc/elements/1.1/";

        if (options.NormalizeDcLanguage)
        {
            var language = packet.GetProperty(dc, "language");
            if (language is not null)
            {
                var normalized = language.Children
                    .Select(child =>
                    {
                        if (child.Kind != XmpNodeKind.Literal ||
                            child.Language is null ||
                            child.Value is null)
                            return child;
                        return new XmpNode(
                            child.NamespaceUri,
                            child.Name,
                            child.Kind,
                            child.Value,
                            child.Language.Trim().ToLowerInvariant(),
                            child.Children,
                            child.Qualifiers);
                    })
                    .ToArray();
                if (!normalized.SequenceEqual(language.Children,
                        XmpNodeRepairEquality.Instance))
                {
                    packet = packet.WithPropertyNode(
                        dc,
                        "language",
                        new XmpNode(
                            language.NamespaceUri,
                            language.Name,
                            language.Kind,
                            language.Value,
                            language.Language,
                            normalized,
                            language.Qualifiers));
                    repairs.Add("normalize-dc-language");
                    changed = true;
                }
            }
        }

        if (options.RemoveMalformedProperties)
        {
            foreach (var property in packet.Properties.ToArray())
            {
                var cleaned = CleanMalformedNode(property);
                if (ReferenceEquals(cleaned, property))
                    continue;
                if (cleaned is null)
                {
                    packet = packet.WithoutProperty(registry, property.NamespaceUri, property.Name);
                    repairs.Add("remove-malformed-properties");
                    changed = true;
                }
                else
                {
                    packet = packet.WithPropertyNode(property.NamespaceUri, property.Name, cleaned);
                    repairs.Add("remove-malformed-properties");
                    changed = true;
                }
            }
        }

        if (!packet.Properties.Any() && options.AddMissingPacket)
        {
            repairs.Add("create-empty-packet");
            changed = true;
        }

        return new MetadataRepairResult(packet, changed,
            Array.AsReadOnly(repairs.Distinct(StringComparer.Ordinal).ToArray()));
    }

    private static XmpNode? CleanMalformedNode(XmpNode node)
    {
        if (node.Kind is XmpNodeKind.Literal or XmpNodeKind.Uri &&
            (node.Value is null || node.Value.Length == 0))
            return null;

        var children = node.Children
            .Select(CleanMalformedNode)
            .Where(child => child is not null)
            .Cast<XmpNode>()
            .ToArray();
        var qualifiers = node.Qualifiers
            .Select(CleanMalformedNode)
            .Where(qualifier => qualifier is not null)
            .Cast<XmpNode>()
            .ToArray();
        if (children.SequenceEqual(node.Children) && qualifiers.SequenceEqual(node.Qualifiers))
            return node;
        return new XmpNode(
            node.NamespaceUri,
            node.Name,
            node.Kind,
            node.Value,
            node.Language,
            children,
            qualifiers);
    }

    public static void WriteRepaired(MetadataRepairResult result, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(destination);
        XmpPacketWriter.Write(result.Packet, destination);
    }

    public static MetadataRepairResult Repair(
        PdfDocument document,
        Stream destination,
        MetadataRepairOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(destination);
        options ??= new MetadataRepairOptions();

        var packet = XmpPacket.Create();
        var changed = false;
        var repairs = new List<string>();
        var metadata = document.Catalog.Metadata(document);

        if (metadata is not null)
        {
            using var packetStream = new MemoryStream(metadata.GetDecodedData());
            var repair = Repair(packetStream, options);
            packet = repair.Packet;
            changed = repair.Changed;
            repairs.AddRange(repair.AppliedRepairs);
        }
        else if (options.AddMissingPacket)
        {
            packet = XmpPacket.Create();
            repairs.Add("create-empty-packet");
            changed = true;
        }

        using var packetBytes = new MemoryStream();
        XmpPacketWriter.Write(packet, packetBytes);
        var rawPacket = packetBytes.ToArray();
        var streamDictionary = new CosDictionary();
        streamDictionary.Set("Type", new CosName("Metadata"u8.ToArray()));
        streamDictionary.Set("Subtype", new CosName("XML"u8.ToArray()));
        var stream = new CosStream(streamDictionary, rawPacket);

        if (metadata is not null)
        {
            if (!TryGetMetadataReference(document, out var key))
                throw new InvalidOperationException("The existing metadata stream has no indirect object key.");
            document.Reader.ReplaceObject(key, stream);
        }
        else
        {
            var key = document.Reader.AddObject(stream);
            document.Catalog.Dictionary.Set("Metadata", new CosIndirectReference(key.ObjectNumber, key.Generation));
            changed = true;
        }

        document.SaveAs(destination);
        return new MetadataRepairResult(packet, changed,
            Array.AsReadOnly(repairs.Distinct(StringComparer.Ordinal).ToArray()));
    }

    private static bool TryGetMetadataReference(PdfDocument document, out CosKey key)
    {
        if (!document.Catalog.Dictionary.TryGetValue("Metadata", out var metadataValue))
        {
            key = default;
            return false;
        }
        if (metadataValue is CosIndirectReference reference)
        {
            key = new CosKey(reference.ObjectNumber, reference.Generation);
            return true;
        }
        if (metadataValue is CosStream stream)
        {
            foreach (var candidate in document.Reader.Keys)
            {
                if (document.Reader.Resolve(candidate) is CosIndirectObject indirect &&
                    ReferenceEquals(indirect.Value, stream))
                {
                    key = candidate;
                    return true;
                }
            }
        }
        key = default;
        return false;
    }

    private sealed class XmpNodeRepairEquality : IEqualityComparer<XmpNode>
    {
        public static XmpNodeRepairEquality Instance { get; } = new();

        public bool Equals(XmpNode? left, XmpNode? right)
        {
            if (ReferenceEquals(left, right))
                return true;
            if (left is null || right is null)
                return false;
            return left.NamespaceUri == right.NamespaceUri &&
                   left.Name == right.Name &&
                   left.Kind == right.Kind &&
                   left.Value == right.Value &&
                   left.Language == right.Language &&
                   left.Children.SequenceEqual(right.Children, Instance) &&
                   left.Qualifiers.SequenceEqual(right.Qualifiers, Instance);
        }

        public int GetHashCode(XmpNode obj) =>
            HashCode.Combine(obj.NamespaceUri, obj.Name, obj.Kind, obj.Value, obj.Language);
    }
}
