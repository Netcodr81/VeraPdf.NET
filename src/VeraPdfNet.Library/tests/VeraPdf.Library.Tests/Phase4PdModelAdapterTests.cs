using System.Text;
using VeraPdf.Model;
using VeraPdf.Model.BaseLayer;
using VeraPdf.Library.Validation.Gf.Model.Cos;
using VeraPdf.Library.Validation.Gf.Model.Pd;
using VeraPdf.Model.CosLayer;
using VeraPdf.Model.External;
using VeraPdf.Model.Operator;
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
        Assert.Single(font.GetLinkedObjects("fontFile"));

        var content = Assert.IsAssignableFrom<IPDContentStream>(
            Assert.Single(page.GetLinkedObjects("ContentStreams")));
        Assert.Null(content.GetundefinedResourceNames());
        Assert.Null(content.GetinheritedResourceNames());
        var namedPropertyOperators = content.GetLinkedObjects("operators")
            .OfType<PdOperatorModelAdapter>()
            .Where(item => item.GetOperatorName() == "BDC")
            .ToArray();
        Assert.Equal(3, namedPropertyOperators.Length);
        var namedProperties = Assert.IsAssignableFrom<ICosDict>(
            Assert.Single(namedPropertyOperators[0].GetLinkedObjects("properties")));
        Assert.Equal("MCID&Lang", namedProperties.GetkeysString());
        var namedLanguage = Assert.IsAssignableFrom<ICosLang>(
            Assert.Single(namedPropertyOperators[0].GetLinkedObjects("Lang")));
        Assert.Equal("fr-CA", namedLanguage.GetunicodeValue());
        Assert.Empty(namedPropertyOperators[1].GetLinkedObjects("properties"));
        Assert.Empty(namedPropertyOperators[1].GetLinkedObjects("Lang"));
        Assert.Empty(namedPropertyOperators[2].GetLinkedObjects("properties"));
        Assert.Empty(namedPropertyOperators[2].GetLinkedObjects("Lang"));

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
    public void FontAdaptersPreserveSubtypeAndCompositeFontLinks()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);

        var cidSystemInfo = new CosDictionary();
        cidSystemInfo.Set("Registry", new CosString(Encoding.ASCII.GetBytes("Adobe")));
        cidSystemInfo.Set("Ordering", new CosString(Encoding.ASCII.GetBytes("Identity")));
        cidSystemInfo.Set("Supplement", new CosInteger(0));
        var cidSet = new VeraPdf.Parser.Cos.CosStream(
            new CosDictionary(), Encoding.ASCII.GetBytes("cid-set"));
        var cidDescriptor = new CosDictionary();
        cidDescriptor.Set("CIDSet", cidSet);
        cidDescriptor.Set("Flags", new CosInteger(4));
        var cidFontDictionary = new CosDictionary();
        cidFontDictionary.Set("Type", new CosName("Font"u8.ToArray()));
        cidFontDictionary.Set("Subtype", new CosName("CIDFontType2"u8.ToArray()));
        cidFontDictionary.Set("CIDSystemInfo", cidSystemInfo);
        cidFontDictionary.Set("CIDToGIDMap", new CosName("Identity"u8.ToArray()));
        cidFontDictionary.Set("FontDescriptor", cidDescriptor);

        var cmapDictionary = new CosDictionary();
        cmapDictionary.Set("CMapName", new CosName("Adobe-Japan1"u8.ToArray()));
        var cmapSystemInfo = new CosDictionary();
        cmapSystemInfo.Set("Registry", new CosString(Encoding.ASCII.GetBytes("Adobe")));
        cmapSystemInfo.Set("Ordering", new CosString(Encoding.ASCII.GetBytes("Japan1")));
        cmapSystemInfo.Set("Supplement", new CosInteger(5));
        cmapDictionary.Set("CIDSystemInfo", cmapSystemInfo);
        cmapDictionary.Set("UseCMap", new CosName("Identity-H"u8.ToArray()));
        var cmapStream = new VeraPdf.Parser.Cos.CosStream(
            cmapDictionary, Encoding.ASCII.GetBytes("/WMode 1 def"));
        var type0Dictionary = new CosDictionary();
        type0Dictionary.Set("Type", new CosName("Font"u8.ToArray()));
        type0Dictionary.Set("Subtype", new CosName("Type0"u8.ToArray()));
        type0Dictionary.Set("BaseFont", new CosName("Composite"u8.ToArray()));
        type0Dictionary.Set("Encoding", cmapStream);
        var descendants = new CosArray();
        descendants.Add(cidFontDictionary);
        type0Dictionary.Set("DescendantFonts", descendants);

        var type0 = Assert.IsAssignableFrom<IPDType0Font>(
            PdFontModelAdapter.FromParserValue(
                new VeraPdf.Parser.Fonts.PdfFont(type0Dictionary), document));
        Assert.Equal("PDType0Font", ((IModelObject) type0).GetObjectType());
        Assert.Equal("Adobe", type0.GetCMapRegistry());
        Assert.Equal("Japan1", type0.GetCMapOrdering());
        Assert.Equal("Adobe", type0.GetCIDFontRegistry());
        Assert.Equal("Identity", type0.GetCIDFontOrdering());
        Assert.Equal(0, type0.GetCIDFontSupplement());
        Assert.Equal(5, type0.GetCMapSupplement());
        Assert.Equal("Adobe-Japan1", type0.GetcmapName());

        var descendant = Assert.IsAssignableFrom<IPDCIDFont>(
            Assert.Single(type0.GetLinkedObjects("DescendantFonts")));
        Assert.Equal("PDCIDFont", ((IModelObject) descendant).GetObjectType());
        Assert.Equal("Identity", descendant.GetCIDToGIDMap());
        Assert.True(descendant.GetcontainsCIDSet());

        var cmap = Assert.IsAssignableFrom<IPDCMap>(
            Assert.Single(type0.GetLinkedObjects("Encoding")));
        Assert.Equal("Adobe-Japan1", cmap.GetCMapName());
        Assert.True(cmap.GetcontainsEmbeddedFile());
        var useCMap = Assert.IsAssignableFrom<IPDReferencedCMap>(
            Assert.Single(cmap.GetLinkedObjects("UseCMap")));
        Assert.Equal("PDReferencedCMap", ((IModelObject) useCMap).GetObjectType());
        Assert.Equal("Identity-H", useCMap.GetCMapName());
        var cmapFile = Assert.IsAssignableFrom<ICMapFile>(
            Assert.Single(cmap.GetLinkedObjects("embeddedFile")));
        Assert.Equal(1, cmapFile.GetWMode());
        Assert.IsAssignableFrom<ICosUnicodeName>(
            Assert.Single(type0.GetLinkedObjects("BaseFont")));

        var cyclicCMapDictionary = new CosDictionary();
        cyclicCMapDictionary.Set("UseCMap", cyclicCMapDictionary);
        var cyclicCMap = new PdCMapModelAdapter(cyclicCMapDictionary, document.Reader);
        Assert.Empty(cyclicCMap.GetLinkedObjects("UseCMap"));

        var type3CharProcs = new CosDictionary();
        type3CharProcs.Set("A", new VeraPdf.Parser.Cos.CosStream(
            new CosDictionary(), Encoding.ASCII.GetBytes("600 0 d0")));
        var type3Dictionary = new CosDictionary();
        type3Dictionary.Set("Subtype", new CosName("Type3"u8.ToArray()));
        type3Dictionary.Set("CharProcs", type3CharProcs);
        var type3 = Assert.IsAssignableFrom<IPDType3Font>(
            PdFontModelAdapter.FromParserValue(
                new VeraPdf.Parser.Fonts.PdfFont(type3Dictionary), document));
        Assert.Equal("PDType3Font", ((IModelObject) type3).GetObjectType());
        Assert.Single(type3.GetLinkedObjects("charStrings"));

        var trueTypeDictionary = new CosDictionary();
        trueTypeDictionary.Set("Subtype", new CosName("TrueType"u8.ToArray()));
        var trueType = Assert.IsAssignableFrom<IPDTrueTypeFont>(
            PdFontModelAdapter.FromParserValue(
                new VeraPdf.Parser.Fonts.PdfFont(trueTypeDictionary), document));
        Assert.Equal("PDTrueTypeFont", ((IModelObject) trueType).GetObjectType());
        Assert.Null(trueType.GetdifferencesAreUnicodeCompliant());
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
    public void FormAndGraphicsAdaptersExposeTypedEvidence()
    {
        var form = new CosDictionary();
        var textField = new CosDictionary();
        textField.Set("FT", new CosName("Tx"u8.ToArray()));
        textField.Set("TU", new CosString(Encoding.ASCII.GetBytes("Text label")));
        textField.Set("V", new CosString(Encoding.ASCII.GetBytes("sample")));
        textField.Set("Ff", new CosInteger(4));
        form.Set("NeedAppearances", new CosBoolean(true));
        var fields = new CosArray();
        fields.Add(textField);
        form.Set("Fields", fields);
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);

        var acroForm = new PdAcroFormModelAdapter(form, document.Reader);
        Assert.True(acroForm.GetNeedAppearances());
        Assert.False(acroForm.GetcontainsXFA());
        var field = Assert.IsAssignableFrom<IPDTextField>(
            Assert.Single(acroForm.GetLinkedObjects("formFields")));
        Assert.Equal("Tx", field.GetFT());
        Assert.Equal("Text label", field.GetTU());
        Assert.Equal(4, field.GetFf());
        Assert.Equal("sample", field.GetV());
        Assert.False(field.GetcontainsRV());

        var state = new CosDictionary();
        state.Set("BM", new CosName("Multiply"u8.ToArray()));
        state.Set("ca", new CosReal(0.25));
        state.Set("SMask", new CosName("None"u8.ToArray()));
        var ext = new PdExtGStateModelAdapter(state, document.Reader);
        Assert.Equal("Multiply", ext.GetBMNameValue());
        Assert.Equal(0.25, ext.Getca());
        Assert.Equal("None", ext.GetSMaskNameValue());
        Assert.True(ext.GetcontainsBM());
        Assert.True(ext.GetcontainsSMask());

        var group = new CosDictionary();
        group.Set("S", new CosName("Transparency"u8.ToArray()));
        Assert.Equal("Transparency",
            new PdGroupModelAdapter(group, document.Reader).GetS());
    }

    [Fact]
    public void AnnotationActionsExposeTypedLinksAndStopNextCycles()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);
        var gotoAction = new CosDictionary();
        gotoAction.Set("S", new CosName("GoTo"u8.ToArray()));
        var namedAction = new CosDictionary();
        namedAction.Set("S", new CosName("Named"u8.ToArray()));
        namedAction.Set("N", new CosName("NextPage"u8.ToArray()));
        gotoAction.Set("Next", namedAction);
        namedAction.Set("Next", gotoAction);

        var annotationDictionary = new CosDictionary();
        annotationDictionary.Set("Subtype", new CosName("Link"u8.ToArray()));
        annotationDictionary.Set("A", gotoAction);
        var annotation = new VeraPdf.Parser.Pd.PdfAnnotation(annotationDictionary);
        var adapter = PdAnnotModelAdapter.CreateForParserValue(annotation, document);

        var action = Assert.IsAssignableFrom<IPDGoToAction>(
            Assert.Single(adapter.GetLinkedObjects("A")));
        Assert.Equal("GoTo", action.GetS());
        Assert.Null(action.GetcontainsStructDestination());
        var next = Assert.IsAssignableFrom<IPDNamedAction>(
            Assert.Single(action.GetLinkedObjects("Next")));
        Assert.Equal("Named", next.GetS());
        Assert.Equal("NextPage", next.GetN());
        Assert.Empty(next.GetLinkedObjects("Next"));

        var additionalActions = new CosDictionary();
        additionalActions.Set("E", namedAction);
        annotationDictionary.Set("AA", additionalActions);
        var aa = Assert.IsAssignableFrom<IPDAdditionalActions>(
            Assert.Single(adapter.GetLinkedObjects("AA")));
        Assert.Null(aa.GetparentType());
        Assert.IsAssignableFrom<IPDNamedAction>(Assert.Single(aa.GetLinkedObjects("Actions")));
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
    public void OutputIntentExposesTypedDestinationIccProfile()
    {
        using var document = PdfDocument.Open(
            new MemoryStream(Encoding.ASCII.GetBytes(CreateFontXObjectPdf())),
            leaveOpen: true);
        var profileBytes = new byte[128];
        Encoding.ASCII.GetBytes("prtr").CopyTo(profileBytes, 12);
        Encoding.ASCII.GetBytes("RGB ").CopyTo(profileBytes, 16);
        Encoding.ASCII.GetBytes("acsp").CopyTo(profileBytes, 36);
        profileBytes[8] = 2;
        profileBytes[9] = 1;
        var profileDictionary = new CosDictionary();
        profileDictionary.Set("N", new CosInteger(3));
        var profile = new CosStream(profileDictionary, profileBytes);
        var intent = new CosDictionary();
        intent.Set("S", new CosName("GTS_PDFA1"u8.ToArray()));
        intent.Set("DestOutputProfile", profile);
        var adapter = new PdOutputIntentModelAdapter(intent, document.Reader);

        var outputProfile = Assert.IsAssignableFrom<IICCOutputProfile>(
            Assert.Single(adapter.GetLinkedObjects("destProfile")));
        Assert.Equal(3, outputProfile.GetN());
        Assert.Equal("prtr", outputProfile.GetdeviceClass());
        Assert.Equal("RGB ", outputProfile.GetcolorSpace());
        Assert.Equal(2.01, outputProfile.Getversion());
        Assert.Equal("GTS_PDFA1", outputProfile.GetS());
        Assert.Null(outputProfile.GetisValid());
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
            "/Span BMC /Span << /MCID 1 /Lang (en-US) " +
            "/ActualText (accessible) /Alt (description) >> BDC BT /F1 12 Tf (Hello) Tj ET EMC " +
            "/Span << /Lang /en /ActualText /not-a-string /Alt false >> BDC EMC " +
            "/Span << >> BDC EMC (not-a-name) BMC");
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

        Assert.All(operators.OfType<PdOperatorModelAdapter>()
                .Where(item => item.GetOperatorName() == "EMC"),
            item => Assert.IsAssignableFrom<IOp_EMC>(item));

        var bmc = Assert.Single(operators.OfType<PdOperatorModelAdapter>(),
            item => item.GetOperatorName() == "BMC" &&
                    item.GetLinkedObjects("tag").Count == 1);
        Assert.IsAssignableFrom<IOp_BMC>(bmc);
        var bmcTag = Assert.IsAssignableFrom<ICosName>(
            Assert.Single(bmc.GetLinkedObjects("tag")));
        Assert.Equal("Span", bmcTag.GetinternalRepresentation());

        var bdcOperators = operators.OfType<PdOperatorModelAdapter>()
            .Where(item => item.GetOperatorName() == "BDC")
            .ToArray();
        Assert.Equal(3, bdcOperators.Length);
        var bdc = Assert.Single(bdcOperators,
            item => item.GetLinkedObjects("Lang").Count == 1);
        Assert.IsAssignableFrom<IOp_BDC>(bdc);
        var bdcTag = Assert.IsAssignableFrom<ICosName>(
            Assert.Single(bdc.GetLinkedObjects("tag")));
        Assert.Equal("Span", bdcTag.GetinternalRepresentation());
        var properties = Assert.IsAssignableFrom<ICosDict>(
            Assert.Single(bdc.GetLinkedObjects("properties")));
        Assert.Equal("MCID&Lang&ActualText&Alt", properties.GetkeysString());
        Assert.Equal(4, properties.Getsize());
        var language = Assert.IsAssignableFrom<ICosLang>(
            Assert.Single(bdc.GetLinkedObjects("Lang")));
        Assert.Equal("en-US", language.GetunicodeValue());
        Assert.Equal("en-US", language.Getvalue());
        var actualText = Assert.IsAssignableFrom<ICosActualText>(
            Assert.Single(bdc.GetLinkedObjects("actualText")));
        Assert.Equal("accessible", actualText.Getvalue());
        var alt = Assert.IsAssignableFrom<ICosAlt>(
            Assert.Single(bdc.GetLinkedObjects("alt")));
        Assert.Equal("description", alt.Getvalue());
        Assert.IsAssignableFrom<IOp_Tj>(Assert.Single(
            operators.OfType<PdOperatorModelAdapter>(),
            item => item.GetOperatorName() == "Tj"));
        var showString = Assert.IsAssignableFrom<ICosString>(
            Assert.Single(Assert.Single(
                    operators.OfType<PdOperatorModelAdapter>(),
                    item => item.GetOperatorName() == "Tj")
                .GetLinkedObjects("showString")));
        Assert.Equal("Hello", showString.Getvalue());
        Assert.Empty(Assert.Single(bdcOperators,
                item => item.GetLinkedObjects("properties").Count == 1 &&
                        item.GetLinkedObjects("Lang").Count == 0 &&
                        ((ICosDict) item.GetLinkedObjects("properties")[0]).Getsize() == 3)
            .GetLinkedObjects("Lang"));
        var malformedTextProperties = Assert.Single(bdcOperators,
            item => item.GetLinkedObjects("properties").Count == 1 &&
                    ((ICosDict) item.GetLinkedObjects("properties")[0]).Getsize() == 3);
        Assert.Empty(malformedTextProperties.GetLinkedObjects("actualText"));
        Assert.Empty(malformedTextProperties.GetLinkedObjects("alt"));
        Assert.Empty(Assert.Single(bdcOperators,
                item => item.GetLinkedObjects("properties").Count == 1 &&
                        ((ICosDict) item.GetLinkedObjects("properties")[0]).Getsize() == 0)
            .GetLinkedObjects("Lang"));

        var malformedTag = Assert.Single(operators.OfType<PdOperatorModelAdapter>(),
            item => item.GetOperatorName() == "BMC" &&
                    item.GetLinkedObjects("tag").Count == 0);
        Assert.Null(malformedTag.GetTag());
    }

    [Fact]
    public void MarkedContentNestingPropagatesTextPresenceToGlyphs()
    {
        var data = Encoding.ASCII.GetBytes(
            "/Span << /ActualText (outer) >> BDC [(A) -120 (B)] TJ " +
            "/Nested BMC (C) Tj /Span << /Alt (inner) >> BDC (D) Tj " +
            "EMC (E) Tj EMC EMC (F) Tj " +
            "/Span /Missing BDC (G) Tj EMC");
        var stream = new VeraPdf.Parser.Cos.CosStream(
            new VeraPdf.Parser.Cos.CosDictionary(),
            data);
        var adapter = PdContentStreamModelAdapter.FromParserValue(
            new PdfContentStream(stream));
        var glyphs = adapter.GetLinkedObjects("operators")
            .OfType<PdOperatorModelAdapter>()
            .SelectMany(item => item.GetLinkedObjects("usedGlyphs")
                .OfType<IGlyph>())
            .ToArray();

        Assert.Equal(7, glyphs.Length);
        Assert.Equal(
            new bool?[] {true, true, true, true, true, false, null},
            glyphs.Select(item => item.GetactualTextPresent()));
        Assert.Equal(
            new bool?[] {false, false, false, true, false, false, null},
            glyphs.Select(item => item.GetaltPresent()));

        var tj = Assert.Single(
            adapter.GetLinkedObjects("operators").OfType<PdOperatorModelAdapter>(),
            item => item.GetOperatorName() == "TJ");
        Assert.IsAssignableFrom<IOp_TJ_Big>(tj);
        var specialStrings = Assert.IsAssignableFrom<ICosArray>(
            Assert.Single(tj.GetLinkedObjects("specialStrings")));
        Assert.Equal(3, specialStrings.Getsize());
        Assert.Equal(
            new[] {"A", "B"},
            tj.GetLinkedObjects("usedGlyphs")
                .Cast<IGlyph>()
                .Select(item => item.GettoUnicode()));
    }

    [Fact]
    public void QuoteTextShowOperatorsExposeContractsAndInheritMarkedContent()
    {
        var data = Encoding.ASCII.GetBytes(
            "/Span << /ActualText (replacement) /Alt (description) >> BDC " +
            "(A) ' 10 20 (BC) \" EMC");
        var stream = new VeraPdf.Parser.Cos.CosStream(
            new VeraPdf.Parser.Cos.CosDictionary(),
            data);
        var operators = PdContentStreamModelAdapter.FromParserValue(
                new PdfContentStream(stream))
            .GetLinkedObjects("operators")
            .OfType<PdOperatorModelAdapter>()
            .ToArray();

        var quote = Assert.Single(operators, item => item.GetOperatorName() == "'");
        Assert.IsAssignableFrom<IOp_Quote>(quote);
        Assert.Equal("A", Assert.IsAssignableFrom<IGlyph>(
            Assert.Single(quote.GetLinkedObjects("usedGlyphs"))).GettoUnicode());

        var doubleQuote = Assert.Single(operators, item => item.GetOperatorName() == "\"");
        Assert.IsAssignableFrom<IOp_DoubleQuote>(doubleQuote);
        Assert.Equal(
            new[] {"B", "C"},
            doubleQuote.GetLinkedObjects("usedGlyphs")
                .Cast<IGlyph>()
                .Select(item => item.GettoUnicode()));
        Assert.All(quote.GetLinkedObjects("usedGlyphs")
                .Concat(doubleQuote.GetLinkedObjects("usedGlyphs"))
                .Cast<IGlyph>(),
            glyph =>
            {
                Assert.True(glyph.GetactualTextPresent());
                Assert.True(glyph.GetaltPresent());
            });
    }

    [Fact]
    public void TextShowGlyphsUsePdfStringTextDecoding()
    {
        var data = Encoding.ASCII.GetBytes(
            "/Span << /ActualText (replacement) >> BDC <FEFFD83DDE00> Tj EMC");
        var stream = new VeraPdf.Parser.Cos.CosStream(
            new VeraPdf.Parser.Cos.CosDictionary(),
            data);
        var operatorAdapter = Assert.Single(
            PdContentStreamModelAdapter.FromParserValue(new PdfContentStream(stream))
                .GetLinkedObjects("operators")
                .OfType<PdOperatorModelAdapter>(),
            item => item.GetOperatorName() == "Tj");

        var glyph = Assert.IsAssignableFrom<IGlyph>(
            Assert.Single(operatorAdapter.GetLinkedObjects("usedGlyphs")));
        Assert.Equal("😀", glyph.GettoUnicode());
        Assert.True(glyph.GetactualTextPresent());
        var showString = Assert.IsAssignableFrom<ICosString>(
            Assert.Single(operatorAdapter.GetLinkedObjects("showString")));
        Assert.True(showString.GetisHex());
        Assert.Equal(12, showString.GethexCount());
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
        Assert.IsAssignableFrom<IPDSMaskImage>(
            Assert.Single(image.GetLinkedObjects("SMask")));
        Assert.IsAssignableFrom<IPDMaskImage>(
            Assert.Single(image.GetLinkedObjects("Mask")));
        var intent = Assert.IsAssignableFrom<ICosRenderingIntent>(
            Assert.Single(image.GetLinkedObjects("Intent")));
        Assert.Equal("RelativeColorimetric", intent.GetinternalRepresentation());
        var alternate = Assert.IsAssignableFrom<IPDXImage>(
            Assert.Single(image.GetLinkedObjects("Alternates")));
        Assert.Equal(1, alternate.GetBitsPerComponent());
        var jpx = Assert.IsAssignableFrom<IJPEG2000>(
            Assert.Single(image.GetLinkedObjects("jpxStream")));
        Assert.Null(jpx.GetnrColorChannels());
        Assert.True(jpx.GethasColorSpace());

        var form = Assert.IsAssignableFrom<IPDXForm>(
            Assert.Single(xobjects, item => item is IPDXForm));
        Assert.Equal("Form", form.GetSubtype());
        Assert.True(form.GetcontainsRef());
    }

    [Fact]
    public void AnnotationAdaptersDispatchSubtypeAndPreserveAvailableFields()
    {
        var markupDictionary = new CosDictionary();
        markupDictionary.Set("Subtype", new CosName("Text"u8.ToArray()));
        markupDictionary.Set("RC", new CosString("review comment"u8.ToArray()));
        var markup = PdAnnotModelAdapter.CreateForParserValue(
            new PdfAnnotation(markupDictionary), null);
        Assert.IsAssignableFrom<IPDMarkupAnnot>(markup);
        Assert.Equal("PDMarkupAnnot", markup.GetObjectType());
        Assert.Equal("review comment", Assert.IsAssignableFrom<IPDMarkupAnnot>(markup).GetRC());

        var fileSpecification = new CosDictionary();
        fileSpecification.Set("AFRelationship", new CosName("Data"u8.ToArray()));
        var fileDictionary = new CosDictionary();
        fileDictionary.Set("Subtype", new CosName("FileAttachment"u8.ToArray()));
        fileDictionary.Set("FS", fileSpecification);
        fileDictionary.Set("RC", new CosString("attached file"u8.ToArray()));
        var fileAttachment = Assert.IsAssignableFrom<IPDFileAttachmentAnnot>(
            PdAnnotModelAdapter.CreateForParserValue(new PdfAnnotation(fileDictionary), null));
        Assert.True(fileAttachment.GetcontainsFS());
        Assert.Equal("Data", fileAttachment.GetAFRelationship());

        var widgetDictionary = new CosDictionary();
        widgetDictionary.Set("Subtype", new CosName("Widget"u8.ToArray()));
        widgetDictionary.Set("FT", new CosName("Tx"u8.ToArray()));
        widgetDictionary.Set("TU", new CosString("Accessible label"u8.ToArray()));
        var widget = Assert.IsAssignableFrom<IPDWidgetAnnot>(
            PdAnnotModelAdapter.CreateForParserValue(new PdfAnnotation(widgetDictionary), null));
        Assert.Equal("Accessible label", widget.GetTU());
        Assert.Null(widget.GetisFieldWidget());

        var linkDictionary = new CosDictionary();
        linkDictionary.Set("Subtype", new CosName("Link"u8.ToArray()));
        var link = PdAnnotModelAdapter.CreateForParserValue(new PdfAnnotation(linkDictionary), null);
        Assert.IsAssignableFrom<IPDLinkAnnot>(link);
        Assert.Contains("PDAnnot", link.GetSuperTypes());
    }

    [Fact]
    public void ImageColorSpaceLinksResolveStandardNamesAliasesAndArrayFamilies()
    {
        var colorSpaces = new CosDictionary();
        colorSpaces.Set("BrandGray", new CosName("DeviceGray"u8.ToArray()));
        var resourceDictionary = new CosDictionary();
        resourceDictionary.Set("ColorSpace", colorSpaces);
        var resources = new PdfResources(resourceDictionary);

        var imageDictionary = new CosDictionary();
        imageDictionary.Set("ColorSpace", new CosName("BrandGray"u8.ToArray()));
        var image = new PdXImageModelAdapter(imageDictionary, resources: resources);
        var resolved = Assert.IsAssignableFrom<IPDDeviceGray>(
            Assert.Single(image.GetLinkedObjects("imageCS")));
        Assert.Equal(1, resolved.GetnrComponents());

        var rgb = new CosArray();
        rgb.Add(new CosName("CalRGB"u8.ToArray()));
        var calibrated = Assert.IsAssignableFrom<IPDCalRGB>(
            PdColorSpaceModelAdapter.CreateForParserValue(rgb));
        Assert.Equal(3, calibrated.GetnrComponents());

        var indexed = new CosArray();
        indexed.Add(new CosName("Indexed"u8.ToArray()));
        Assert.Equal(1, Assert.IsAssignableFrom<IPDIndexed>(
            PdColorSpaceModelAdapter.CreateForParserValue(indexed)).GetnrComponents());

        var separation = new CosArray();
        separation.Add(new CosName("Separation"u8.ToArray()));
        separation.Add(new CosName("SpotOrange"u8.ToArray()));
        separation.Add(new CosName("DeviceRGB"u8.ToArray()));
        var separationFunction = new CosDictionary();
        separationFunction.Set("FunctionType", new CosInteger(2));
        separation.Add(separationFunction);
        Assert.Equal("SpotOrange", Assert.IsAssignableFrom<IPDSeparation>(
            PdColorSpaceModelAdapter.CreateForParserValue(separation)).Getname());
        var separationAlternate = Assert.IsAssignableFrom<IPDDeviceRGB>(
            Assert.Single(PdColorSpaceModelAdapter.CreateForParserValue(separation)!
                .GetLinkedObjects("alternate")));
        Assert.Equal(3, separationAlternate.GetnrComponents());
        Assert.IsAssignableFrom<ICosUnicodeName>(
            Assert.Single(PdColorSpaceModelAdapter.CreateForParserValue(separation)!
                .GetLinkedObjects("colorantName")));
        Assert.Equal(2, Assert.IsAssignableFrom<IPDFunction>(
            Assert.Single(PdColorSpaceModelAdapter.CreateForParserValue(separation)!
                .GetLinkedObjects("tintTransform"))).GetFunctionType());

        var indexedWithBase = new CosArray();
        indexedWithBase.Add(new CosName("Indexed"u8.ToArray()));
        indexedWithBase.Add(new CosName("DeviceGray"u8.ToArray()));
        Assert.IsAssignableFrom<IPDDeviceGray>(Assert.Single(
            PdColorSpaceModelAdapter.CreateForParserValue(indexedWithBase)!
                .GetLinkedObjects("base")));

        var deviceN = new CosArray();
        deviceN.Add(new CosName("DeviceN"u8.ToArray()));
        var deviceNNames = new CosArray();
        deviceNNames.Add(new CosName("Cyan"u8.ToArray()));
        deviceNNames.Add(new CosName("SpotOrange"u8.ToArray()));
        deviceN.Add(deviceNNames);
        deviceN.Add(new CosName("DeviceCMYK"u8.ToArray()));
        var deviceNFunction = new CosDictionary();
        deviceNFunction.Set("FunctionType", new CosInteger(0));
        deviceN.Add(deviceNFunction);
        var deviceNModel = Assert.IsAssignableFrom<IPDDeviceN>(
            PdColorSpaceModelAdapter.CreateForParserValue(deviceN));
        Assert.Equal(2, deviceNModel.GetnrComponents());
        Assert.IsAssignableFrom<IPDDeviceCMYK>(
            Assert.Single(deviceNModel.GetLinkedObjects("alternate")));
        Assert.Equal(["Cyan", "SpotOrange"], deviceNModel.GetLinkedObjects("colorantNames")
            .Cast<ICosUnicodeName>()
            .Select(name => name.GetinternalRepresentation()));
        Assert.Equal(0, Assert.IsAssignableFrom<IPDFunction>(
            Assert.Single(deviceNModel.GetLinkedObjects("tintTransform"))).GetFunctionType());

        var iccHeader = new byte[128];
        "prtr"u8.CopyTo(iccHeader.AsSpan(12));
        "CMYK"u8.CopyTo(iccHeader.AsSpan(16));
        "acsp"u8.CopyTo(iccHeader.AsSpan(36));
        iccHeader[8] = 4;
        iccHeader[9] = 3;
        var iccDictionary = new CosDictionary();
        iccDictionary.Set("N", new CosInteger(4));
        var iccStream = new CosStream(iccDictionary, iccHeader);
        var iccBased = new CosArray();
        iccBased.Add(new CosName("ICCBased"u8.ToArray()));
        iccBased.Add(iccStream);
        var iccModel = PdColorSpaceModelAdapter.CreateForParserValue(iccBased)!;
        Assert.Equal("PDICCBasedCMYK", iccModel.GetObjectType());
        var iccProfile = Assert.IsAssignableFrom<IICCInputProfile>(
            Assert.Single(iccModel.GetLinkedObjects("iccProfile")));
        Assert.Equal(4, iccProfile.GetN());
        Assert.Equal("prtr", iccProfile.GetdeviceClass());
        Assert.Equal("CMYK", iccProfile.GetcolorSpace());
        Assert.Equal(4.03, iccProfile.Getversion());
        Assert.Null(iccProfile.GetisValid());
        Assert.Null(Assert.IsAssignableFrom<IPDICCBased>(iccModel).GetICCProfileIndirect());

        var indirectIccBased = new CosArray();
        indirectIccBased.Add(new CosName("ICCBased"u8.ToArray()));
        indirectIccBased.Add(new CosIndirectReference(5, 0));
        var indirectIcc = Assert.IsAssignableFrom<IPDICCBased>(
            PdColorSpaceModelAdapter.CreateForParserValue(indirectIccBased));
        Assert.Equal("5 0", indirectIcc.GetICCProfileIndirect());
        Assert.Null(Assert.IsAssignableFrom<IICCInputProfile>(
            Assert.Single(indirectIcc.GetLinkedObjects("iccProfile"))).GetN());

        var cyclicColorSpaces = new CosDictionary();
        cyclicColorSpaces.Set("CycleA", new CosName("CycleB"u8.ToArray()));
        cyclicColorSpaces.Set("CycleB", new CosName("CycleA"u8.ToArray()));
        var cyclicResourcesDictionary = new CosDictionary();
        cyclicResourcesDictionary.Set("ColorSpace", cyclicColorSpaces);
        Assert.Null(PdColorSpaceModelAdapter.CreateForParserValue(
            new CosName("CycleA"u8.ToArray()),
            resources: new PdfResources(cyclicResourcesDictionary)));

        Assert.Null(PdColorSpaceModelAdapter.CreateForParserValue(
            new CosName("UnknownSpace"u8.ToArray())));

        var softMask = new PdSoftMaskImageModelAdapter(imageDictionary, null, false);
        Assert.Empty(softMask.GetLinkedObjects("imageCS"));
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
            "6 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /JPXDecode /Intent /RelativeColorimetric /Alternates [<< /Image 10 0 R /DefaultForPrinting true >>] /SMask 8 0 R /Mask 9 0 R /Length 0 >>\nstream\n\nendstream\nendobj\n",
            "7 0 obj\n<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] /Ref <<>> /Length 0 >>\nstream\n\nendstream\nendobj\n",
            "8 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /Length 0 >>\nstream\n\nendstream\nendobj\n",
            "9 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true /Length 0 >>\nstream\n\nendstream\nendobj\n",
            "10 0 obj\n<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 1 /Length 0 >>\nstream\n\nendstream\nendobj\n"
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
        pdf.Append("trailer\n<< /Size 8 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string CreatePhase4Pdf()
    {
        var content = "BT /F1 12 Tf (Hello) Tj ET " +
                      "/Span /Named BDC EMC /Span /Broken BDC EMC /Span /Missing BDC EMC";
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
            "4 0 obj\n<< /Font << /F1 8 0 R >> " +
            "/Properties << /Named 11 0 R /Broken 12 0 R >> >>\nendobj\n",
            $"5 0 obj\n<< /Length {contentBytes.Length} >>\nstream\n{content}\nendstream\nendobj\n",
            "6 0 obj\n<< /Type /StructTreeRoot >>\nendobj\n",
            "7 0 obj\n<< /Type /Annot /Subtype /Text /F 4 /Rect [10 20 110 70] " +
            "/CA 0.5 /Contents (hello) /Lang (en) /A <<>> /AA <<>> >>\nendobj\n",
            "8 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica " +
            "/FontDescriptor 9 0 R >>\nendobj\n",
            $"9 0 obj\n<< /Type /FontDescriptor /Flags 96 /ItalicAngle 11 " +
            $"/FontFile2 10 0 R >>\nendobj\n",
            $"10 0 obj\n<< /Type /EmbeddedFile /Subtype /FontFile2 /Length {fontBytes.Length} >>\n" +
            $"stream\nFontData\nendstream\nendobj\n",
            "11 0 obj\n<< /MCID 7 /Lang (fr-CA) >>\nendobj\n",
            "12 0 obj\n42\nendobj\n"
        };

        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 13\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 13 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }
}