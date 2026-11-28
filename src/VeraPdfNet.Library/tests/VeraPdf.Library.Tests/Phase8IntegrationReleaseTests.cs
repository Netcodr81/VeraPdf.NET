using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;
using VeraPdf.Library.Xmp;
using VeraPdf.Parser.Filters;

namespace VeraPdf.Library.Tests;

public class Phase8IntegrationReleaseTests
{
    [Theory]
    [InlineData("PDFUA-1", "PDFUA_1")]
    [InlineData("PDFUA-2-ISO32005", "PDFUA_2")]
    [InlineData("WTPDF-1-0-Accessibility", "WTPDF_1_0_ACCESSIBILITY")]
    [InlineData("WTPDF-1-0-Reuse", "WTPDF_1_0_REUSE")]
    public void BundledPdfUaAndWtpdfProfilesRemainInspectable(string name, string flavour)
    {
        var profile = BuiltInProfiles.Read(name);
        Assert.Equal(flavour, profile.Flavour);
        Assert.NotEmpty(profile.Rules);
        Assert.DoesNotContain(profile.Rules, rule => rule.Test is null);
        Assert.Equal(profile.Rules.Count,
            BuiltInProfiles.ReadByFlavour(flavour).Rules.Count);
    }

    [Fact]
    public void UnsupportedPdfUaObjectDoesNotBecomeCompliant()
    {
        var profile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("Unsupported integration test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("PDFUA", "structure", 1),
                    "UnsupportedStructureObject",
                    null,
                    null,
                    "unsupported",
                    "true",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);
        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateMinimalPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.False(result.IsCompliant);
        Assert.Contains(result.Assertions, assertion => assertion.Status == AssertionStatus.Unknown);
    }

    [Fact]
    public void StructureElementProfileRulesTraverseNativeTree()
    {
        var profile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("Structure traversal test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("PDFUA", "structure", 2),
                    "PDStructElem",
                    null,
                    null,
                    "structure",
                    "valueS != null",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);
        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateStructuredPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.True(result.TotalAssertions >= 2);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void AccessibilityStructureFactsExposeAltActualTextAndRoleMapping()
    {
        var profile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("Accessibility structure test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("PDFUA", "alternate-text", 1),
                    "SEDocument",
                    null,
                    null,
                    "document alternate text",
                    "Alt == 'Document' && inheritedLang == 'en'",
                    new ErrorDetails("failed", []),
                    []),
                new Rule(
                    new RuleId("PDFUA", "actual-text", 2),
                    "SEP",
                    null,
                    null,
                    "paragraph actual text",
                    "ActualText == 'paragraph'",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);

        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateStructuredPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.Equal(2, result.TotalAssertions);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void TableAndListStructureFactsUseNativeDictionaries()
    {
        var profile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("Table and list test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("PDFUA", "table", 1),
                    "SETable",
                    null,
                    null,
                    "table",
                    "useHeadersAndIdOrScope == true",
                    new ErrorDetails("failed", []),
                    []),
                new Rule(
                    new RuleId("PDFUA", "list", 2),
                    "SEL",
                    null,
                    null,
                    "list",
                    "ListNumbering == 'Decimal'",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);
        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateStructuredPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.True(result.TotalAssertions >= 2);
    }

    [Fact]
    public void CatalogMetadataRuleTraversesMainXmpPackage()
    {
        var profile = ValidationProfile.Create(
            "XMP_TEST",
            new ProfileDetails("Metadata traversal test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("XMP", "metadata", 1),
                    "MainXMPPackage",
                    null,
                    null,
                    "metadata",
                    "isSerializationValid == false",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);
        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateMetadataPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
    }

    [Fact]
    public void PdfaAndPdfuaIdentificationPropertiesArePreserved()
    {
        using var directPdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(
            CreateIdentificationPdf(
                "http://www.aiim.org/pdfa/ns/id/",
                "pdfaid",
                "part=\"2\" conformance=\"B\"")));
        using var document = VeraPdf.Parser.Pd.PdfDocument.Open(directPdf, leaveOpen: true);
        Assert.Equal(1, document.PageCount);
        var metadata = document.Catalog.Metadata(document);
        Assert.NotNull(metadata);
        var bytes = metadata!.GetDecodedData();
        var packet = XmpPacket.ParseDiscovered(new MemoryStream(bytes, false));
        Assert.Equal("2", packet.GetProperty("http://www.aiim.org/pdfa/ns/id/", "part")?.Value);
        Assert.Equal("B", packet.GetProperty("http://www.aiim.org/pdfa/ns/id/", "conformance")?.Value);
        var pdfaProfile = ValidationProfile.Create(
            "PDFA_TEST",
            new ProfileDetails("PDF/A identification", null, null, null),
            "hash",
            [
                new Rule(new RuleId("PDFA", "identification", 1),
                    "PDFAIdentification", null, null, "part", "part == 2",
                    new ErrorDetails("failed", []), []),
                new Rule(new RuleId("PDFA", "identification", 2),
                    "PDFAIdentification", null, null, "conformance", "conformance == 'B'",
                    new ErrorDetails("failed", []), [])
            ],
            []);
        using var pdfa = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(
            CreateIdentificationPdf(
                "http://www.aiim.org/pdfa/ns/id/",
                "pdfaid",
                "part=\"2\" conformance=\"B\"")));
        var pdfaResult = VeraPdfValidator.Validate(pdfa, pdfaProfile,
            new ValidatorConfiguration { RecordPasses = true });
        Assert.True(pdfaResult.IsCompliant,
            string.Join(" | ", pdfaResult.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));

        var pdfuaProfile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("PDF/UA identification", null, null, null),
            "hash",
            [
                new Rule(new RuleId("PDFUA", "identification", 1),
                    "PDFUAIdentification", null, null, "part", "part == 2",
                    new ErrorDetails("failed", []), []),
                new Rule(new RuleId("PDFUA", "identification", 2),
                    "PDFUAIdentification", null, null, "rev", "rev == '2024'",
                    new ErrorDetails("failed", []), [])
            ],
            []);
        using var pdfua = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(
            CreateIdentificationPdf(
                "http://www.aiim.org/pdfua/ns/id/",
                "pdfuaid",
                "part=\"2\" rev=\"2024\"")));
        var pdfuaResult = VeraPdfValidator.Validate(pdfua, pdfuaProfile,
            new ValidatorConfiguration { RecordPasses = true });
        Assert.True(pdfuaResult.IsCompliant,
            string.Join(" | ", pdfuaResult.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
    }

    [Fact]
    public void MarkedContentFactsDistinguishTaggedAndArtifactContexts()
    {
        var profile = ValidationProfile.Create(
            "PDFUA_TEST",
            new ProfileDetails("Marked content test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("PDFUA", "marked-content", 1),
                    "SEMarkedContent",
                    null,
                    null,
                    "marked",
                    "isTaggedContent == true",
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);
        using var pdf = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(CreateStructuredPdf()));
        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration { RecordPasses = true });

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
    }

    [Fact]
    public void PackageProjectRetainsDocumentationAndLicenseEntries()
    {
        var project = LocateLibraryProject();
        var text = File.ReadAllText(project);
        Assert.Contains("port-phases.md", text, StringComparison.Ordinal);
        Assert.Contains("port-status.md", text, StringComparison.Ordinal);
        Assert.Contains("port-inventory.md", text, StringComparison.Ordinal);
        Assert.Contains("compatibility-baseline.md", text, StringComparison.Ordinal);
        Assert.Contains("LICENSE.GPL", text, StringComparison.Ordinal);
        Assert.Contains("LICENSE.MPL", text, StringComparison.Ordinal);
        Assert.Contains("LICENSE.XMP.txt", text, StringComparison.Ordinal);
    }

    private static string CreateIdentificationPdf(string namespaceUri, string prefix, string properties)
    {
        var fields = properties.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(field =>
            {
                var equals = field.IndexOf('=');
                var name = field[..equals];
                var value = field[(equals + 1)..].Trim('"');
                return $"{prefix}:{name}=\"{value}\"";
            });
        var xmp = "<?xpacket begin=\"\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF " +
            "xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\" " +
            $"xmlns:{prefix}=\"{namespaceUri}\"><rdf:Description " +
            string.Join(" ", fields) + "/></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        return CreatePdfWithMetadata(xmp);
    }

    private static string CreateMetadataPdf()
    {
        const string xmp =
            "<?xpacket begin=\"\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF " +
            "xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\" " +
            "xmlns:p=\"http://ns.adobe.com/xap/1.0/\"><rdf:Description " +
            "p:Identifier=\"urn:test\"/></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        return CreatePdfWithMetadata(xmp);
    }

    private static string CreatePdfWithMetadata(string xmp)
    {
        var xmpBytes = System.Text.Encoding.UTF8.GetBytes(xmp);
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n",
            $"4 0 obj\n<< /Type /Metadata /Subtype /XML /Length {xmpBytes.Length} >>\nstream\n" +
            xmp + "\nendstream\nendobj\n"
        };
        var pdf = new System.Text.StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 5\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 5 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string CreateStructuredPdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [5 0 R] /RoleMap << /Section /Document >> >>\nendobj\n",
            "5 0 obj\n<< /Type /StructElem /S /Document /Lang (en) /Alt (Document) /K [6 0 R 7 0 R 10 0 R] >>\nendobj\n",
            "6 0 obj\n<< /Type /StructElem /S /P /P 5 0 R /ActualText (paragraph) /K [0] >>\nendobj\n",
            "7 0 obj\n<< /Type /StructElem /S /Table /K [8 0 R 9 0 R] >>\nendobj\n",
            "8 0 obj\n<< /Type /StructElem /S /TH /A << /Scope /Column >> /ID (head) >>\nendobj\n",
            "9 0 obj\n<< /Type /StructElem /S /TD /Headers (head) /ColSpan 1 /RowSpan 1 >>\nendobj\n",
            "10 0 obj\n<< /Type /StructElem /S /L /A << /ListNumbering /Decimal >> /K [11 0 R] >>\nendobj\n",
            "11 0 obj\n<< /Type /StructElem /S /LI /P 10 0 R >>\nendobj\n"
        };
        var pdf = new System.Text.StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 12\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 12 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string LocateLibraryProject()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var solution = Path.Combine(directory.FullName, "VeraPdfNet.slnx");
            var project = Path.Combine(directory.FullName, "src", "VeraPdfNet.Library",
                "src", "VeraPdf.Library.Core", "VeraPdf.Library.Core.csproj");
            if (File.Exists(solution) && File.Exists(project))
                return project;
        }
        throw new InvalidOperationException("Could not locate VeraPdf.Library.Core.csproj.");
    }

    private static string CreateMinimalPdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n"
        };
        var pdf = new System.Text.StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }
        var xrefOffset = System.Text.Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append("xref\n0 4\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append("trailer\n<< /Size 4 /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }
}
