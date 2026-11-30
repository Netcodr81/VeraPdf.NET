using System.Text;
using VeraPdf.Library.Features;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Tests;

public class Phase6FeatureRepairTests
{
    [Fact]
    public void ExtractsNativeFeatureReportAndXml()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf())),
            leaveOpen: true);
        var report = PdfFeatureReport.Extract(document);

        Assert.Equal(document.PageCount, report.PageCount);
        Assert.Equal(document.Reader.PdfVersion, report.PdfVersion);
        Assert.False(report.ContainsCatalogMetadata);
        Assert.Single(report.MediaBoxOrientations);
        Assert.Equal("Portrait", report.MediaBoxOrientations[0]);
        Assert.Empty(report.Annotations);
        Assert.Empty(report.Fonts);
        Assert.Empty(report.XObjects ?? []);
        Assert.Equal(0, report.StructureElementCount);
        Assert.Contains("<pdfFeatures>", report.ToXml(), StringComparison.Ordinal);
        Assert.Contains("<pageCount>1</pageCount>", report.ToXml(), StringComparison.Ordinal);
        Assert.Contains("\"pageCount\": 1", report.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void RepairsMissingXmpPacketAndWritesWithoutClosingStream()
    {
        using var source = new MemoryStream();
        var result = MetadataRepair.Repair(source);
        Assert.True(result.Changed);
        Assert.Contains("create-empty-packet", result.AppliedRepairs);

        using var destination = new MemoryStream();
        MetadataRepair.WriteRepaired(result, destination);
        Assert.True(destination.CanWrite);
        Assert.True(destination.Length > 0);
    }

    [Fact]
    public void MalformedMetadataCanBeReplacedOrRejectedByOptions()
    {
        using var malformed = new MemoryStream(Encoding.ASCII.GetBytes("not xml"));
        var result = MetadataRepair.Repair(malformed);
        Assert.True(result.Changed);

        using var strict = new MemoryStream(Encoding.ASCII.GetBytes("not xml"));
        Assert.ThrowsAny<Exception>(() =>
            MetadataRepair.Repair(strict, new MetadataRepairOptions(AddMissingPacket: false)));
    }

    [Fact]
    public void RepairsMissingMetadataAndReopensFromRewrittenPdf()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf())),
            leaveOpen: false);
        using var rewritten = new MemoryStream();

        var result = MetadataRepair.Repair(document, rewritten);

        Assert.True(result.Changed);
        Assert.Contains("create-empty-packet", result.AppliedRepairs);
        rewritten.Position = 0;
        using var reopened = PdfDocument.Open(rewritten, leaveOpen: true);
        Assert.NotNull(reopened.Catalog.Metadata(reopened));
    }

    [Fact]
    public void RepairsExistingMetadataAndReopensFromRewrittenPdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n",
            "4 0 obj\n<< /Type /Metadata /Subtype /XML /Length 8 >>\nstream\nnot xml\nendstream\nendobj\n"
        };
        var validPdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(validPdf.ToString());
            validPdf.Append(objects[index]);
        }
        var xrefOffset = Encoding.ASCII.GetByteCount(validPdf.ToString());
        validPdf.Append("xref\n0 5\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            validPdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        validPdf.Append("trailer\n<< /Size 5 /Root 1 0 R >>\n");
        validPdf.Append($"startxref\n{xrefOffset}\n%%EOF");

        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(validPdf.ToString())),
            leaveOpen: false);
        using var rewritten = new MemoryStream();
        var result = MetadataRepair.Repair(document, rewritten);

        Assert.True(result.Changed);
        rewritten.Position = 0;
        using var reopened = PdfDocument.Open(rewritten, leaveOpen: true);
        Assert.NotNull(reopened.Catalog.Metadata(reopened));
    }

    [Fact]
    public void FeatureAndRepairInputsRejectNulls()
    {
        Assert.Throws<ArgumentNullException>(() => PdfFeatureReport.Extract(null!));
        Assert.Throws<ArgumentNullException>(() => MetadataRepair.Repair(null!));
        Assert.Throws<ArgumentNullException>(() => MetadataRepair.WriteRepaired(null!, new MemoryStream()));
        Assert.Throws<ArgumentNullException>(() => MetadataRepair.WriteRepaired(
            new MetadataRepairResult(VeraPdf.Library.Xmp.XmpPacket.Create(), false, []), null!));
    }

    private static string CreatePdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n"
        };
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 4\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 4 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }
}
