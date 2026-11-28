using System.Text;
using VeraPdf.Library.Validation.Gf.Model.Cos;
using VeraPdf.Library.Validation.Gf.Model.Pd;
using VeraPdf.Model.CosLayer;
using VeraPdf.Model.PDLayer;
using VeraPdf.Parser.Cos;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Tests;

public class Phase4PdModelAdapterTests
{
    [Fact]
    public void DocumentPageResourcesContentAnnotationAndFontExposeParserData()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreatePhase4Pdf())),
            leaveOpen: true);

        var documentAdapter = Assert.IsAssignableFrom<IPDDocument>(
            PdDocumentModelAdapter.FromParserValue(document));
        Assert.True(documentAdapter.GetcontainsLang());
        Assert.True(documentAdapter.GetcontainsAA());
        Assert.True(documentAdapter.GetcontainsStructTreeRoot());
        Assert.True(documentAdapter.GetcontainsAlternatePresentations());
        Assert.Equal("1.7", documentAdapter.GetpdfVersion());
        Assert.Equal("Portrait", documentAdapter.GetmostCommonOrientation());

        var page = Assert.IsAssignableFrom<IPDPage>(
            Assert.Single(documentAdapter.GetLinkedObjects("Pages")));
        Assert.True(page.GetcontainsAnnotations());
        Assert.True(page.GetcontainsPresSteps());
        Assert.True(page.GetcontainsAA());
        Assert.Equal("S", page.GetTabs());
        Assert.Equal("Portrait", page.Getorientation());
        Assert.Equal(0, page.GetpageNumber());

        var resources = Assert.IsAssignableFrom<IPDResources>(
            Assert.Single(page.GetLinkedObjects("Resources")));
        Assert.Contains(resources.GetLinkedObjects("resourcesNames"),
            name => name.GetObjectType() == "CosName");

        var font = Assert.IsAssignableFrom<IPDFont>(
            Assert.Single(resources.GetLinkedObjects("Fonts")));
        Assert.Equal("Font", font.GetType());
        Assert.Equal("Type1", font.GetSubtype());
        Assert.Equal("Helvetica", font.GetfontName());
        Assert.False(font.GetisSymbolic());
        Assert.True(font.GetcontainsFontFile());
        Assert.Equal("FontFile2", font.GetfontFileSubtype());
        Assert.True(font.GetisItalic());

        var content = Assert.IsAssignableFrom<IPDContentStream>(
            Assert.Single(page.GetLinkedObjects("ContentStreams")));
        Assert.Null(content.GetundefinedResourceNames());
        Assert.Null(content.GetinheritedResourceNames());

        var annotation = Assert.IsAssignableFrom<IPDAnnot>(
            Assert.Single(page.GetLinkedObjects("Annotations")));
        Assert.Equal("Text", annotation.GetSubtype());
        Assert.Equal(4, annotation.GetF());
        Assert.Equal(100, annotation.Getwidth());
        Assert.Equal(50, annotation.Getheight());
        Assert.True(annotation.GetcontainsLang());
        Assert.True(annotation.GetcontainsA());
        Assert.True(annotation.GetcontainsAA());
        Assert.Equal("hello", annotation.GetContents());
    }

    [Fact]
    public void CosDocumentUsesNativeCatalogAndTrailerEvidence()
    {
        var bytes = Encoding.ASCII.GetBytes(CreatePhase4Pdf());
        using var document = PdfDocument.Open(
            new MemoryStream(bytes, writable: false),
            leaveOpen: true);
        var adapter = Assert.IsAssignableFrom<ICosDocument>(
            CosDocumentModelAdapter.FromPdf(document.Reader, bytes));

        Assert.True(adapter.GetMarked());
        Assert.True(adapter.GetSuspects());
        Assert.True(adapter.GetDisplayDocTitle());
        Assert.True(adapter.GetNeedsRendering());
        Assert.True(adapter.GetcontainsEmbeddedFiles());
        Assert.Equal("S1 S2", adapter.GetRequirements());
        Assert.Equal("Marked&Suspects", adapter.GetMarkInfo());
        Assert.Equal("DisplayDocTitle", adapter.GetViewerPreferences());
    }

    [Fact]
    public void EncryptionAndSimpleFontAdaptersExposeNativeEvidence()
    {
        var encryption = new CosDictionary();
        encryption.Set("P", new CosInteger(-4));
        var prefix = "%PDF-1.7\n";
        var catalogObject = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        var pages = "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n";
        var catalogOffset = Encoding.ASCII.GetByteCount(prefix);
        var pagesOffset = catalogOffset + Encoding.ASCII.GetByteCount(catalogObject);
        var xrefOffset = pagesOffset + Encoding.ASCII.GetByteCount(pages);
        var minimalPdf = prefix + catalogObject + pages +
            "xref\n0 3\n" +
            "0000000000 65535 f \n" +
            $"{catalogOffset:0000000000} 00000 n \n" +
            $"{pagesOffset:0000000000} 00000 n \n" +
            "trailer\n<< /Size 3 /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF";
        using (var reader = VeraPdf.Parser.PdfDocumentReader.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(minimalPdf)),
            leaveOpen: false))
        {
            var adapter = new PdEncryptionModelAdapter(encryption, reader);
            Assert.Equal(-4, adapter.GetP());
        }

        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);
        var catalog = PdDocumentModelAdapter.FromParserValue(document);
        var page = Assert.IsAssignableFrom<IPDPage>(
            Assert.Single(catalog.GetLinkedObjects("Pages")));
        var resources = Assert.IsAssignableFrom<IPDResources>(
            Assert.Single(page.GetLinkedObjects("Resources")));
        var font = Assert.IsAssignableFrom<IPDSimpleFont>(
            Assert.Single(resources.GetLinkedObjects("Fonts")));
        Assert.True(font.GetisStandard());
        Assert.Null(font.GetFirstChar());
        Assert.Equal("WinAnsiEncoding", font.GetEncoding());
        Assert.False(font.GetcontainsDifferences());
    }

    [Fact]
    public void InlineImageExposesNativeParametersAndData()
    {
        var stream = new VeraPdf.Parser.Cos.CosStream(
            new VeraPdf.Parser.Cos.CosDictionary(),
            Encoding.ASCII.GetBytes("BI /W 2 /H 1 /BPC 8 /I true ID \u0000\u0001 EI"));
        var content = new VeraPdf.Parser.Pd.PdfContentStream(stream);
        var image = Assert.Single(content.GetInlineImages());
        var adapter = new PdInlineImageModelAdapter(image);

        Assert.Equal(8, adapter.GetBitsPerComponent());
        Assert.Equal(2, image.RawData.Length);
        Assert.True(adapter.GetInterpolate());
        Assert.Equal("Image", adapter.GetSubtype());
    }

    [Fact]
    public void LinkAnnotationExposesNamedDestination()
    {
        var dictionary = new CosDictionary();
        dictionary.Set("Subtype", new CosName("Link"u8.ToArray()));
        dictionary.Set("Dest", new CosName("chapter"u8.ToArray()));
        var annotation = new VeraPdf.Parser.Pd.PdfAnnotation(dictionary);
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);
        var adapter = new PdLinkAnnotModelAdapter(annotation, document);

        var destination = Assert.IsAssignableFrom<VeraPdf.Model.PDLayer.IPDDestination>(
            Assert.Single(adapter.GetLinkedObjects("Dest")));
        Assert.False(destination.GetisStructDestination());
        Assert.Equal("chapter", Assert.IsAssignableFrom<PdDestinationModelAdapter>(
            destination).Getentries());
    }

    [Fact]
    public void OutputIntentsExposeIndirectProfileIdentity()
    {
        var first = new CosDictionary();
        first.Set("S", new CosName("GTS_PDFA1"u8.ToArray()));
        first.Set("DestOutputProfile", new CosIndirectReference(7, 0));
        var second = new CosDictionary();
        second.Set("S", new CosName("GTS_PDFA1"u8.ToArray()));
        second.Set("DestOutputProfile", new CosIndirectReference(7, 0));
        var intents = new OutputIntentsModelAdapter([first, second], null!);

        Assert.True(intents.GetsameOutputProfileIndirect());
        Assert.Equal("7 0&7 0", intents.GetoutputProfileIndirects());
        Assert.Equal(2, intents.GetnumberOfPDFAOutputIntents());
    }

    [Fact]
    public void MissingOrMalformedPageDataPreservesNullAndEmptyResults()
    {
        var dictionary = new VeraPdf.Parser.Cos.CosDictionary();
        var page = new PdfPage(dictionary, null);
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreatePhase4Pdf())),
            leaveOpen: true);

        var pageAdapter = Assert.IsAssignableFrom<IPDPage>(
            PdPageModelAdapter.FromParserValue(page, document, 42));
        Assert.False(pageAdapter.GetcontainsAnnotations());
        Assert.False(pageAdapter.GetcontainsPresSteps());
        Assert.False(pageAdapter.GetcontainsAA());
        Assert.Null(pageAdapter.GetTabs());
        Assert.Null(pageAdapter.Getorientation());
        Assert.Equal(42, pageAdapter.GetpageNumber());
        Assert.Empty(pageAdapter.GetLinkedObjects("Annotations"));
        Assert.Empty(pageAdapter.GetLinkedObjects("ContentStreams"));
        Assert.Empty(pageAdapter.GetLinkedObjects("Resources"));
    }

    [Fact]
    public void ContentStreamExposesParsedOperatorObjects()
    {
        var data = Encoding.ASCII.GetBytes(
            "/Span BMC /Span << /MCID 1 >> BDC BT /F1 12 Tf (Hello) Tj ET EMC");
        var stream = new VeraPdf.Parser.Cos.CosStream(
            new VeraPdf.Parser.Cos.CosDictionary(),
            data);
        var adapter = PdContentStreamModelAdapter.FromParserValue(
            new PdfContentStream(stream));
        var operators = adapter.GetLinkedObjects("operators");

        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_BMC");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_BDC");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_BT");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_Tf");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_Tj");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_ET");
        Assert.Contains(operators,
            item => item.GetObjectType() == "Op_EMC");
    }

    [Fact]
    public void GlyphAdaptersPreservePuaAndMissingEvidence()
    {
        var privateUse = new PdGlyphModelAdapter(
            null, null, null, null, null, "\uE000");
        Assert.True(privateUse.GetunicodePUA());
        Assert.True(privateUse.GetisRealContent());
        Assert.Null(privateUse.GetactualTextPresent());

        var missingMapping = new PdGlyphModelAdapter(
            null, null, null, null, null, null);
        Assert.Null(missingMapping.GetunicodePUA());
        Assert.Null(missingMapping.GettoUnicode());
    }

    [Fact]
    public void FontAndXObjectResourcesExposeNativeSubtypeEvidence()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);
        var catalog = PdDocumentModelAdapter.FromParserValue(document);
        var page = Assert.IsAssignableFrom<IPDPage>(
            Assert.Single(catalog.GetLinkedObjects("Pages")));
        var resources = Assert.IsAssignableFrom<IPDResources>(
            Assert.Single(page.GetLinkedObjects("Resources")));

        var font = Assert.IsAssignableFrom<IPDType1Font>(
            Assert.Single(resources.GetLinkedObjects("Fonts")));
        Assert.Equal("Helvetica", font.GetfontName());
        Assert.Equal("Type1", font.GetSubtype());
        Assert.True(font.GetisStandard());

        var xobjects = resources.GetLinkedObjects("XObjects");
        var image = Assert.IsAssignableFrom<IPDXImage>(
            Assert.Single(xobjects, item => item is IPDXImage));
        Assert.Equal("Image", image.GetSubtype());
        Assert.Equal(8, image.GetBitsPerComponent());
        Assert.False(image.GetisMask());

        var form = Assert.IsAssignableFrom<IPDXForm>(
            Assert.Single(xobjects, item => item is IPDXForm));
        Assert.Equal("Form", form.GetSubtype());
        Assert.True(form.GetcontainsRef());
    }

    [Fact]
    public void AdapterFactoriesRejectNullParserValues()
    {
        Assert.Throws<ArgumentNullException>(() => PdDocumentModelAdapter.FromParserValue(null!));
        Assert.Throws<ArgumentNullException>(() => PdPageModelAdapter.FromParserValue(null!, null!, 0));
        Assert.Throws<ArgumentNullException>(() => PdContentStreamModelAdapter.FromParserValue(null!));
        Assert.Throws<ArgumentNullException>(() => PdAnnotModelAdapter.FromParserValue(null!));
    }

    private static string CreateFontXObjectPdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] /Resources 4 0 R >>\nendobj\n",
            "4 0 obj\n<< /Font << /F1 5 0 R >> /XObject << /Im1 6 0 R /Fm1 7 0 R >> >>\nendobj\n",
            "5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n",
            "6 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /Length 0 >>\nstream\n\nendstream\nendobj\n",
            "7 0 obj\n<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] /Ref <<>> /Length 0 >>\nstream\n\nendstream\nendobj\n"
        };
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 8\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 8 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string CreatePhase4Pdf()
    {
        var content = "BT /F1 12 Tf (Hello) Tj ET";
        var contentBytes = Encoding.ASCII.GetBytes(content);
        var fontBytes = Encoding.ASCII.GetBytes("FontData");
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /Lang (en) /AA <<>> " +
            "/StructTreeRoot 6 0 R /NeedsRendering true " +
            "/MarkInfo << /Marked true /Suspects true >> " +
            "/ViewerPreferences << /DisplayDocTitle true >> " +
            "/Requirements [<< /S /S1 >> << /S /S2 >>] " +
            "/Names << /AlternatePresentations <<>> /EmbeddedFiles <<>> >> >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
            "/Resources 4 0 R /Contents 5 0 R /Annots [7 0 R] /Tabs /S /AA <<>> " +
            "/PresSteps <<>> >>\nendobj\n",
            "4 0 obj\n<< /Font << /F1 8 0 R >> >>\nendobj\n",
            $"5 0 obj\n<< /Length {contentBytes.Length} >>\nstream\n{content}\nendstream\nendobj\n",
            "6 0 obj\n<< /Type /StructTreeRoot >>\nendobj\n",
            "7 0 obj\n<< /Type /Annot /Subtype /Text /F 4 /Rect [10 20 110 70] " +
            "/CA 0.5 /Contents (hello) /Lang (en) /A <<>> /AA <<>> >>\nendobj\n",
            "8 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica " +
            "/FontDescriptor 9 0 R >>\nendobj\n",
            $"9 0 obj\n<< /Type /FontDescriptor /Flags 32 /ItalicAngle 11 " +
            $"/FontFile2 10 0 R >>\nendobj\n",
            $"10 0 obj\n<< /Type /EmbeddedFile /Subtype /FontFile2 /Length {fontBytes.Length} >>\n" +
            $"stream\nFontData\nendstream\nendobj\n"
        };

        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 11\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 11 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }
}
