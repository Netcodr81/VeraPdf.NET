using System.Text;
using VeraPdf.Library.Accessibility;
using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;
using VeraPdf.Library.Validation.Gf.Model.Pd;
using VeraPdf.Model.PDLayer;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Tests;

public sealed class Phase9AccessibilityTests
{
    [Fact]
    public void ContrastRatioUsesWcagSrgbLuminanceAndIsSymmetric()
    {
        var black = new WcagRgbColor(0, 0, 0);
        var white = new WcagRgbColor(1, 1, 1);

        Assert.Equal(21, WcagContrast.ContrastRatio(black, white), 10);
        Assert.Equal(WcagContrast.ContrastRatio(black, white), WcagContrast.ContrastRatio(white, black));
        Assert.Equal(1, WcagContrast.ContrastRatio(black, black), 10);
        Assert.True(WcagContrast.MeetsTextContrast(black, white));
        Assert.False(WcagContrast.MeetsTextContrast(new WcagRgbColor(0.5, 0.5, 0.5), white));
        Assert.True(WcagContrast.MeetsTextContrast(new WcagRgbColor(0.5, 0.5, 0.5), white, largeText: true));
        Assert.Equal(4.5, WcagContrast.MinimumTextContrastRatio());
        Assert.Equal(3, WcagContrast.MinimumTextContrastRatio(largeText: true));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void ContrastAlgorithmRejectsUnknownOrOutOfRangeColorComponents(double component)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WcagContrast.RelativeLuminance(new WcagRgbColor(component, 0, 0)));
    }

    [Fact]
    public void StructureRuleTraversalFollowsKidArrayReadingOrder()
    {
        var profile = CreateProfile(
            ("PDStructElem", "valueS == 'Div'", "valueS"),
            ("PDStructElem", "valueS == 'P'", "valueS"));
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            "/Lang (fr)",
            "5 0 R",
            "<< /Type /StructElem /S /Document /K [6 0 R << /Type /MCR /MCID 42 >> 9 0 R] >>",
            "<< /Type /StructElem /S /Div /P 5 0 R /Lang (de) /K [7 0 R] >>",
            "<< /Type /StructElem /S /Sect /P 6 0 R /K [8 0 R] >>",
            "<< /Type /StructElem /S /P /P 7 0 R /K [0] >>",
            "<< /Type /StructElem /S /P /P 5 0 R /K [1] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(10, result.TotalAssertions);
        Assert.Equal(new[]
        {
            AssertionStatus.Failed, AssertionStatus.Passed, AssertionStatus.Failed,
            AssertionStatus.Failed, AssertionStatus.Failed,
            AssertionStatus.Failed, AssertionStatus.Failed, AssertionStatus.Failed,
            AssertionStatus.Passed, AssertionStatus.Passed
        }, result.Assertions.Select(assertion => assertion.Status));
    }

    [Fact]
    public void StructureContextsTerminateOnCyclicKidReferences()
    {
        var profile = CreateProfile("PDStructElem", "valueS == 'Document'", "valueS");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Document /K 5 0 R >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant);
        Assert.Equal(1, result.TotalAssertions);
        Assert.Single(result.Assertions);
    }

    [Theory]
    [InlineData("6 0 R", false)]
    [InlineData("<< /Type /MCR /MCID 0 >>", true)]
    [InlineData("<< /MCID 0 >>", true)]
    [InlineData("<< /Type /OBJR /Obj 8 0 R >>", true)]
    [InlineData("0", true)]
    public void StructureNodeContentItemFactExcludesNestedStructureElements(
        string kid,
        bool expected)
    {
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /Document /K {kid} >>",
            "<< /Type /StructElem /S /P /P 5 0 R /K [0] >>")));
        using var document = PdfDocument.Open(pdf);
        var structure = Assert.IsType<PdfStructure>(document.Catalog.Structure(document));
        var rootKids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
            document.Reader.ResolveReference(structure.Dictionary.Entries["K"]));
        var elementDictionary = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
            document.Reader.ResolveDictionary(rootKids.Values[0]));
        var element = Assert.IsAssignableFrom<PdStructElemModelAdapter>(
            PdStructElemModelAdapter.FromParserValue(elementDictionary, document.Reader));

        Assert.Equal(expected, element.GethasContentItems());
    }

    [Theory]
    [InlineData("5 0 R", "5 0 R")]
    [InlineData("<< /Type /StructElem /S /P /K [0] >>", null)]
    public void MarkedContentExposesItsOwningStructureElementObjectKey(
        string structureElement,
        string? expectedObjectKey)
    {
        string[] elements = structureElement == "5 0 R"
            ? ["<< /Type /StructElem /S /P /K [0] >>"]
            : [];
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateStructuredPdf(string.Empty, structureElement, elements)));
        using var document = PdfDocument.Open(pdf);
        var structure = Assert.IsType<PdfStructure>(document.Catalog.Structure(document));
        var rootKids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
            document.Reader.ResolveReference(structure.Dictionary.Entries["K"]));
        var elementDictionary = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
            document.Reader.ResolveDictionary(rootKids.Values[0]));
        var element = Assert.IsAssignableFrom<PdStructElemModelAdapter>(
            PdStructElemModelAdapter.FromParserValue(elementDictionary, document.Reader));

        Assert.True(element.GethasContentItems());
        Assert.Equal(expectedObjectKey, element.GetparentStructureElementObjectKey());
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Div", false)]
    public void ArtifactFactIncludesIndirectStructureAncestors(string ancestorType, bool expected)
    {
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /{ancestorType} /K [6 0 R] >>",
            "<< /Type /StructElem /S /P /P 5 0 R /K [0] >>")));
        using var document = PdfDocument.Open(pdf);
        var structure = Assert.IsType<PdfStructure>(document.Catalog.Structure(document));
        var rootKids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
            document.Reader.ResolveReference(structure.Dictionary.Entries["K"]));
        var ancestor = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
            document.Reader.ResolveDictionary(rootKids.Values[0]));
        var childKids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
            document.Reader.ResolveReference(ancestor.Entries["K"]));
        var child = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
            document.Reader.ResolveDictionary(childKids.Values[0]));
        var element = Assert.IsAssignableFrom<PdStructElemModelAdapter>(
            PdStructElemModelAdapter.FromParserValue(child, document.Reader));

        Assert.Equal(expected, element.GetisArtifact());
    }

    [Fact]
    public void ArtifactFactReturnsUnknownForCyclicParentChains()
    {
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /P /P 6 0 R /K [0] >>",
            "<< /Type /StructElem /S /Div /P 5 0 R >>")));
        using var document = PdfDocument.Open(pdf);
        var structure = Assert.IsType<PdfStructure>(document.Catalog.Structure(document));
        var rootKids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
            document.Reader.ResolveReference(structure.Dictionary.Entries["K"]));
        var elementDictionary = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
            document.Reader.ResolveDictionary(rootKids.Values[0]));
        var element = Assert.IsAssignableFrom<PdStructElemModelAdapter>(
            PdStructElemModelAdapter.FromParserValue(elementDictionary, document.Reader));

        Assert.Null(element.GetisArtifact());
    }

    [Fact]
    public void StructureElementsInheritCatalogLanguageThroughTheModelTraversal()
    {
        var profile = CreateProfile("SEP",
            "parentStructureTag == 'Sect' ? inheritedLang == 'de' : inheritedLang == 'fr'",
            "inheritedLang");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            "/Lang (fr)",
            "5 0 R",
            "<< /Type /StructElem /S /Document /K [6 0 R 9 0 R] >>",
            "<< /Type /StructElem /S /Div /P 5 0 R /Lang (de) /K [7 0 R] >>",
            "<< /Type /StructElem /S /Sect /P 6 0 R /K [8 0 R] >>",
            "<< /Type /StructElem /S /P /P 7 0 R /K [0] >>",
            "<< /Type /StructElem /S /P /P 5 0 R /K [1] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.RuleId}: {assertion.Status} [{string.Join(",", assertion.ErrorArguments?.Select(arg => arg.Value) ?? [])}]")));
        Assert.Equal(2, result.Assertions.Count);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom /P >>", AssertionStatus.Failed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom /Custom >>", AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Other /P >>", AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom /P >>", AssertionStatus.Failed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom /Custom >>", AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Other /P >>", AssertionStatus.Passed)]
    public void BuiltInPdfUa2AndWtpdfRulesRejectRoleMappingWithinAnExplicitNamespace(
        string profileFlavour,
        string specification,
        string roleMap,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var namespaceRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.2.4" &&
            rule.Id.TestNumber == 3);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [namespaceRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /Custom " +
            $"/NS << /Type /Namespace /NS (urn:example:structure) /RoleMapNS {roleMap} >> /K [0] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Fact]
    public void BuiltInPdfUa1TableRulesAccountForColumnAndRowSpans()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var tableRules = sourceProfile.Rules
            .Where(rule => rule.Id.Specification == "ISO_14289_1" &&
                           rule.Id.Clause == "7.2" &&
                           rule.Id.TestNumber is 41 or 42 or 43)
            .ToArray();
        Assert.Equal(3, tableRules.Length);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            tableRules, sourceProfile.Variables);

        using var regularTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdf(
            [
                CreateTableCell(),
                CreateTableCell()
            ],
            [
                CreateTableCell(),
                CreateTableCell()
            ])));
        using var spanningTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdf(
            [
                CreateTableCell(rowSpan: 2),
                CreateTableCell()
            ],
            [
                CreateTableCell()
            ])));
        using var columnSpanningTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdf(
            [
                CreateTableCell(columnSpan: 2),
                CreateTableCell()
            ],
            [
                CreateTableCell(),
                CreateTableCell(),
                CreateTableCell()
            ])));
        using var wrongRowColumnCountPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdf(
            [
                CreateTableCell(),
                CreateTableCell()
            ],
            [
                CreateTableCell()
            ])));
        using var wrongColumnRowCountPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdf(
            [
                CreateTableCell(rowSpan: 3),
                CreateTableCell()
            ],
            [
                CreateTableCell()
            ])));

        var regular = VeraPdfValidator.Validate(regularTablePdf, profile);
        var spanning = VeraPdfValidator.Validate(spanningTablePdf, profile);
        var columnSpanning = VeraPdfValidator.Validate(columnSpanningTablePdf, profile);
        var wrongColumns = VeraPdfValidator.Validate(wrongRowColumnCountPdf, profile);
        var wrongRows = VeraPdfValidator.Validate(wrongColumnRowCountPdf, profile);

        Assert.True(regular.IsCompliant);
        Assert.True(spanning.IsCompliant);
        Assert.True(columnSpanning.IsCompliant);
        Assert.Equal(AssertionStatus.Failed,
            Assert.Single(wrongColumns.Assertions, assertion => assertion.RuleId.TestNumber == 43).Status);
        Assert.Equal(AssertionStatus.Failed,
            Assert.Single(wrongRows.Assertions, assertion => assertion.RuleId.TestNumber == 41).Status);
    }

    [Theory]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, 2, "(H1)", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, 2, "(H1)", "[(Missing)]",
        AssertionStatus.Passed, AssertionStatus.Failed)]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, 2, "", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Failed)]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, 2, "(H1)", "[1]",
        AssertionStatus.Passed, AssertionStatus.Failed)]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, 2, "(H1)", "",
        AssertionStatus.Failed, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, 6, "(H1)", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, 6, "(H1)", "[(Missing)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, 6, "", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, 6, "(H1)", "[1]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, 6, "(H1)", "",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, 6, "(H1)", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, 6, "(H1)", "[(Missing)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, 6, "", "[(H1)]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, 6, "(H1)", "[1]",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, 6, "(H1)", "",
        AssertionStatus.Passed, AssertionStatus.Passed)]
    public void BuiltInAccessibilityTableHeaderRulesResolveIdsWithinTheContainingTable(
        string flavour,
        string specification,
        string clause,
        int associationTest,
        int unknownHeaderTest,
        string headerId,
        string headers,
        AssertionStatus expectedAssociationStatus,
        AssertionStatus expectedUnknownHeaderStatus)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(flavour);
        var headerRules = sourceProfile.Rules
            .Where(rule => rule.Id.Specification == specification &&
                           rule.Id.Clause == clause &&
                           (rule.Id.TestNumber == associationTest ||
                            rule.Id.TestNumber == unknownHeaderTest))
            .ToArray();
        Assert.Equal(2, headerRules.Length);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            headerRules, sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateHeaderTablePdf(headerId, headers)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expectedAssociationStatus,
            Assert.Single(result.Assertions, assertion => assertion.RuleId.TestNumber == associationTest).Status);
        Assert.Equal(expectedUnknownHeaderStatus,
            Assert.Single(result.Assertions, assertion => assertion.RuleId.TestNumber == unknownHeaderTest).Status);
        Assert.Equal(
            expectedAssociationStatus == AssertionStatus.Passed &&
            expectedUnknownHeaderStatus == AssertionStatus.Passed,
            result.IsCompliant);
    }

    [Theory]
    [InlineData("7.5-t01-pass-a.pdf", AssertionStatus.Passed)]
    [InlineData("7.5-t01-fail-a.pdf", AssertionStatus.Failed)]
    public void OfficialVeraPdfCorpusTableRuleCasesMatchExpectedOutcome(
        string fileName,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var tableHeaderRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == "ISO_14289_1" &&
            rule.Id.Clause == "7.5" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [tableHeaderRule], sourceProfile.Variables);
        var path = Path.Combine(AppContext.BaseDirectory, "phase9-corpus", fileName);
        using var pdf = File.OpenRead(path);

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
        if (expected == AssertionStatus.Passed)
            Assert.All(result.Assertions, assertion =>
                Assert.Equal(AssertionStatus.Passed, assertion.Status));
        else
            Assert.Contains(result.Assertions, assertion =>
                assertion.Status == AssertionStatus.Failed);
    }

    [Theory]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.5", 1, AssertionStatus.Failed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 5, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 5, AssertionStatus.Passed)]
    public void AutomaticTableHeaderInferenceFollowsTheProfileFamily(
        string flavour,
        string specification,
        string clause,
        int testNumber,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(flavour);
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == specification &&
            candidate.Id.Clause == clause &&
            candidate.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAutoHeaderTablePdf()));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnnotationStructureParentTreeLinksAreValidatedThroughNativeProfileRules(bool nestedParentTree)
    {
        var profile = CreateProfile(
            ("PDAnnot", "structParentType == 'CustomAnnot'", "structParentType"),
            ("PDAnnot", "structParentStandardType == 'Annot'", "structParentStandardType"),
            ("PDAnnot", "structParentObjectKey == '6 0 R'", "structParentObjectKey"),
            ("PDAnnot", "Alt == 'description'", "Alt"),
            ("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference"));
        var fixture = CreateAnnotationPdf("[4 6 0 R]", nestedParentTree);
        using (var document = PdfDocument.Open(new MemoryStream(Encoding.ASCII.GetBytes(fixture))))
        {
            var parsedAnnotation = document.Pages.Single().GetAnnotations(document).Single();
            Assert.Equal(4, parsedAnnotation.GetInteger("StructParent"));
            var structure = Assert.IsType<PdfStructure>(document.Catalog.Structure(document));
            var parentTree = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
                document.Reader.ResolveDictionary(structure.Dictionary.Entries["ParentTree"]));
            var numberTreeLeaf = parentTree;
            if (nestedParentTree)
            {
                var kids = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
                    document.Reader.ResolveReference(parentTree.Entries["Kids"]));
                numberTreeLeaf = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
                    document.Reader.ResolveDictionary(kids.Values[0]));
            }

            var numbers = Assert.IsType<VeraPdf.Parser.Cos.CosArray>(
                document.Reader.ResolveReference(numberTreeLeaf.Entries["Nums"]));
            Assert.Equal(4, Assert.IsType<VeraPdf.Parser.Cos.CosInteger>(numbers.Values[0]).Value);
            var parentElement = Assert.IsType<VeraPdf.Parser.Cos.CosDictionary>(
                document.Reader.ResolveReference(numbers.Values[1]));
            Assert.True(parentElement.TryGetValue("S", out _));
            var properties = Assert.IsAssignableFrom<PdAnnotModelAdapter>(
                PdAnnotModelAdapter.CreateForParserValue(parsedAnnotation, document));
            Assert.Equal("CustomAnnot", properties.GetstructParentType());
            Assert.Equal("Annot", properties.GetstructParentStandardType());
            Assert.Equal("6 0 R", properties.GetstructParentObjectKey());
            Assert.Equal("description", properties.GetAlt());
            Assert.True(properties.GethasMatchingObjectReference());
            Assert.Equal(0, properties.GetF());
        }

        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(fixture));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(5, result.TotalAssertions);
        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.RuleId}: {assertion.Status} [{string.Join(",", assertion.ErrorArguments?.Select(arg => arg.Value) ?? [])}]")));
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void ParentTreeAssociationWithDifferentObjrTargetFailsTheNativeLinkRule()
    {
        var profile = CreateProfile("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", objectReference: "3 0 R")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("8 0 R", AssertionStatus.Passed)]
    [InlineData("3 0 R", AssertionStatus.Failed)]
    public void BuiltInPdfUa1AnnotationRuleChecksTheObjrTarget(string objectReference, AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == "7.18.1" && rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", objectReference: objectReference)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        var assertion = Assert.Single(result.Assertions);
        Assert.True(assertion.Status == expected, assertion.Message ?? assertion.ErrorMessage ??
            string.Join(" | ", result.Assertions.Select(item => $"{item.Status}:{item.RuleId}")));
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Theory]
    [InlineData("Widget", "Form", "7.18.4", "8 0 R", AssertionStatus.Passed)]
    [InlineData("Widget", "Form", "7.18.4", "3 0 R", AssertionStatus.Failed)]
    [InlineData("Link", "Link", "7.18.5", "8 0 R", AssertionStatus.Passed)]
    [InlineData("Link", "Link", "7.18.5", "3 0 R", AssertionStatus.Failed)]
    public void BuiltInPdfUa1WidgetAndLinkRulesCheckTheObjrTarget(
        string subtype,
        string structureType,
        string clause,
        string objectReference,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == clause && rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", objectReference: objectReference,
                annotationSubtype: subtype, structureElementType: structureType)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        var assertion = Assert.Single(result.Assertions);
        Assert.True(assertion.Status == expected, assertion.Message ?? assertion.ErrorMessage ??
            string.Join(" | ", result.Assertions.Select(item => $"{item.Status}:{item.RuleId}")));
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Theory]
    [InlineData("[10 10 20 20]", false)]
    [InlineData("[99 10 101 20]", false)]
    [InlineData("[100 10 110 20]", true)]
    public void AnnotationOutsideCropBoxUsesRectangleIntersection(string rectangle, bool expected)
    {
        using var document = PdfDocument.Open(new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationRect: rectangle))));
        var annotation = Assert.IsAssignableFrom<PdAnnotModelAdapter>(
            PdAnnotModelAdapter.CreateForParserValue(
                document.Pages.Single().GetAnnotations(document).Single(), document));

        Assert.Equal(expected, annotation.GetisOutsideCropBox());
    }

    [Theory]
    [InlineData("/F1 Do", "/Span << /MCID 0 >> BDC EMC", AssertionStatus.Passed)]
    [InlineData("/F1 Do /F1 Do", "/Span << /MCID 0 >> BDC EMC", AssertionStatus.Failed)]
    [InlineData("/F1 Do /F1 Do", "/Span BMC EMC", AssertionStatus.Passed)]
    public void BuiltInPdfUa1FormRuleChecksRepeatedSemanticFormInvocations(
        string pageContent,
        string formContent,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == "7.20" && rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateFormXObjectPdf(pageContent, formContent)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Fact]
    public void FormRuleResolvesNamedMarkedContentProperties()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == "7.20" && rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateFormXObjectPdf("/F1 Do", "/Span /P BDC EMC", namedProperties: true)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Passed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void FormRuleTraversesNestedFormInvocations()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == "7.20" && rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateFormXObjectPdf("/F1 Do", "/F2 Do /F2 Do", nestedForm: true)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(2, result.Assertions.Count);
        Assert.Equal(
            [AssertionStatus.Passed, AssertionStatus.Failed],
            result.Assertions.Select(assertion => assertion.Status));
        Assert.False(result.IsCompliant);
    }

    [Theory]
    [InlineData(
        "/Span << /MCID 0 >> BDC EMC",
        "<< /Type /MCR /Pg 3 0 R /MCID 0 >>",
        "[6 0 R]",
        false,
        true)]
    [InlineData(
        "/Span << /MCID 0 >> BDC EMC",
        "0",
        "[6 0 R]",
        true,
        true)]
    [InlineData(
        "/Span << /MCID 0 >> BDC EMC",
        "<< /Type /MCR /Pg 3 0 R /MCID 1 >>",
        "[6 0 R]",
        false,
        false)]
    [InlineData(
        "/Span << /MCID 0 >> BDC EMC",
        "<< /Type /MCR /Pg 8 0 R /MCID 0 >>",
        "[6 0 R]",
        false,
        false)]
    [InlineData(
        "/Span << /MCID 1 >> BDC EMC",
        "<< /Type /MCR /Pg 3 0 R /MCID 1 >>",
        "[6 0 R]",
        false,
        false)]
    [InlineData(
        "/Span << /MCID 0 >> BDC EMC",
        "[<< /Type /MCR /Pg 3 0 R /MCID 0 >> << /Type /MCR /Pg 3 0 R /MCID 1 >>]",
        "[6 0 R 6 0 R]",
        false,
        false)]
    public void PageParentTreeAndMarkedContentAssociationsAreBidirectional(
        string pageContent,
        string structureElementKids,
        string parentArray,
        bool nestedParentTree,
        bool expected)
    {
        var profile = CreateProfile(
            "PDPage",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePageMarkedContentPdf(
            pageContent, structureElementKids, parentArray, nestedParentTree)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, result.IsCompliant);
        Assert.Equal(
            expected ? AssertionStatus.Passed : AssertionStatus.Failed,
            Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void PageParentTreeCheckResolvesNamedPropertyListsAndAllowsUntaggedContent()
    {
        var profile = CreateProfile(
            "PDPage",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var taggedPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePageMarkedContentPdf(
            "/Span /P BDC EMC",
            "<< /Type /MCR /Pg 3 0 R /MCID 0 >>",
            "[6 0 R]",
            namedProperties: true)));
        using var untaggedPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePageMarkedContentPdf(
            "q Q",
            "<< /Type /MCR /Pg 3 0 R /MCID 0 >>",
            "[6 0 R]",
            includeStructParents: false)));

        var tagged = VeraPdfValidator.Validate(taggedPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var untagged = VeraPdfValidator.Validate(untaggedPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(tagged.IsCompliant);
        Assert.True(untagged.IsCompliant);
        Assert.All(tagged.Assertions.Concat(untagged.Assertions),
            assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void PageParentTreeCheckDoesNotPassWhenNamedPropertiesCannotBeResolved()
    {
        var profile = CreateProfile(
            "PDPage",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePageMarkedContentPdf(
            "/Span /Missing BDC EMC",
            "<< /Type /MCR /Pg 3 0 R /MCID 0 >>",
            "[6 0 R]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData(1, 1, 0, true)]
    [InlineData(1, 1, 1, false)]
    [InlineData(1, 2, 0, false)]
    [InlineData(-1, 1, 0, false)]
    public void FormParentTreeAndMarkedContentAssociationsAreBidirectional(
        int structParentKey,
        int parentTreeKey,
        int markedContentReferenceId,
        bool expected)
    {
        var profile = CreateProfile(
            "PDXForm",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateFormParentTreePdf(
            structParentKey,
            parentTreeKey,
            markedContentReferenceId)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, result.IsCompliant);
        Assert.Equal(
            expected ? AssertionStatus.Passed : AssertionStatus.Failed,
            Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void AnnotationWithoutParentTreeEntryFailsTheSupportedStructureAssociationRule()
    {
        var profile = CreateProfile("PDAnnot", "structParentStandardType == 'Annot'", "structParentStandardType");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAnnotationPdf("[]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    private static ValidationProfile CreateProfile(string objectName, string test, string argument) =>
        CreateProfile((objectName, test, argument));

    private static ValidationProfile CreateProfile(params (string ObjectName, string Test, string Argument)[] rules) =>
        ValidationProfile.Create(
            "ACCESSIBILITY_TEST",
            new ProfileDetails("Accessibility test", null, null, null),
            "hash",
            rules.Select((rule, index) => new Rule(
                new RuleId("ACCESSIBILITY", "structure", index + 1), rule.ObjectName, null, null,
                "accessibility", rule.Test,
                new ErrorDetails("failed", [new ErrorArgument(rule.Argument, rule.Argument)]), [])),
            []);

    private static string CreateStructuredPdf(string catalogEntries, string rootKids, params string[] elements)
    {
        var objects = new List<string>
        {
            $"1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R {catalogEntries} >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n",
            $"4 0 obj\n<< /Type /StructTreeRoot /K [{rootKids}] >>\nendobj\n"
        };
        for (var index = 0; index < elements.Length; index++)
            objects.Add($"{index + 5} 0 obj\n{elements[index]}\nendobj\n");

        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Count + 1];
        for (var index = 0; index < objects.Count; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string CreateFormXObjectPdf(
        string pageContent,
        string formContent,
        bool namedProperties = false,
        bool nestedForm = false)
    {
        var formResources = nestedForm
            ? "<< /XObject << /F2 6 0 R >> >>"
            : namedProperties
                ? "<< /Properties << /P << /MCID 0 >> >> >>"
                : "<< >>";
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] " +
            "/Resources << /XObject << /F1 4 0 R >> >> /Contents 5 0 R >>\nendobj\n",
            CreateStreamObject(4,
                $"/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources {formResources}",
                formContent),
            CreateStreamObject(5, "", pageContent)
        };
        if (nestedForm)
            objects.Add(CreateStreamObject(6,
                "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << >>",
                "/Span << /MCID 0 >> BDC EMC"));

        return BuildPdf(objects);
    }

    private static string CreatePageMarkedContentPdf(
        string pageContent,
        string structureElementKids,
        string parentArray,
        bool nestedParentTree = false,
        bool namedProperties = false,
        bool includeStructParents = true)
    {
        var pageEntries = includeStructParents ? "/StructParents 0 " : "";
        var propertyResources = namedProperties
            ? "/Resources << /Properties << /P << /MCID 0 >> >> >> "
            : "";
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            $"3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] " +
            $"/Contents 5 0 R {pageEntries}{propertyResources}>>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [6 0 R] /ParentTree 7 0 R >>\nendobj\n",
            CreateStreamObject(5, "", pageContent),
            $"6 0 obj\n<< /Type /StructElem /S /P /Pg 3 0 R /K {structureElementKids} >>\nendobj\n"
        };
        if (nestedParentTree)
        {
            objects.Add("7 0 obj\n<< /Kids [8 0 R] >>\nendobj\n");
            objects.Add($"8 0 obj\n<< /Nums [0 {parentArray}] >>\nendobj\n");
        }
        else
            objects.Add($"7 0 obj\n<< /Nums [0 {parentArray}] >>\nendobj\n");

        return BuildPdf(objects);
    }

    private static string CreateTablePdf(string[] firstRowCells, string[] secondRowCells)
    {
        var rows =
            $"<< /Type /StructElem /S /TR /K [{string.Join(" ", firstRowCells)}] >> " +
            $"<< /Type /StructElem /S /TR /K [{string.Join(" ", secondRowCells)}] >>";
        return CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /Table /K [{rows}] >>");
    }

    private static string CreateHeaderTablePdf(string headerId, string headers) =>
        CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Table /K [6 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [7 0 R 8 0 R] >>",
            $"<< /Type /StructElem /S /TH /P 6 0 R {HeaderIdEntry(headerId)}/K [0] >>",
            $"<< /Type /StructElem /S /TD /P 6 0 R {HeadersEntry(headers)}/K [1] >>");

    private static string CreateAutoHeaderTablePdf() =>
        CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Table /K [6 0 R 7 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [8 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [9 0 R] >>",
            "<< /Type /StructElem /S /TH /P 6 0 R /K [0] >>",
            "<< /Type /StructElem /S /TD /P 7 0 R /K [1] >>");

    private static string HeaderIdEntry(string headerId) =>
        string.IsNullOrEmpty(headerId) ? "" : $"/ID {headerId} ";

    private static string HeadersEntry(string headers) =>
        string.IsNullOrEmpty(headers) ? "" : $"/A << /O /Table /Headers {headers} >> ";

    private static string CreateTableCell(int rowSpan = 1, int columnSpan = 1)
    {
        var spanAttributes = (rowSpan == 1 ? "" : $"/RowSpan {rowSpan} ") +
                             (columnSpan == 1 ? "" : $"/ColSpan {columnSpan}");
        var attributes = spanAttributes.Length == 0 ? "" : $"/A << /O /Table {spanAttributes} >>";
        return $"<< /Type /StructElem /S /TD /K [0] {attributes} >>";
    }

    private static string CreateFormParentTreePdf(
        int structParentKey,
        int parentTreeKey,
        int markedContentReferenceId)
    {
        var structParents = structParentKey < 0 ? "" : $"/StructParents {structParentKey} ";
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 6 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] " +
            "/Resources << /XObject << /F1 4 0 R >> >> /Contents 5 0 R >>\nendobj\n",
            CreateStreamObject(4,
                $"/Type /XObject /Subtype /Form /BBox [0 0 10 10] {structParents}/Resources << >>",
                "/Span << /MCID 0 >> BDC EMC"),
            CreateStreamObject(5, "", "/F1 Do"),
            "6 0 obj\n<< /Type /StructTreeRoot /K [8 0 R] /ParentTree 7 0 R >>\nendobj\n",
            $"7 0 obj\n<< /Nums [{parentTreeKey} [8 0 R]] >>\nendobj\n",
            $"8 0 obj\n<< /Type /StructElem /S /Span /Pg 3 0 R " +
            $"/K << /Type /MCR /Pg 3 0 R /Stm 4 0 R /MCID {markedContentReferenceId} >> >>\nendobj\n"
        };

        return BuildPdf(objects);
    }

    private static string CreateStreamObject(int objectNumber, string dictionaryEntries, string content) =>
        $"{objectNumber} 0 obj\n<< {dictionaryEntries} /Length {Encoding.ASCII.GetByteCount(content)} >>\n" +
        $"stream\n{content}\nendstream\nendobj\n";

    private static string BuildPdf(IReadOnlyList<string> objects)
    {
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Count + 1];
        for (var index = 0; index < objects.Count; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(objects[index]);
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }

    private static string CreateAnnotationPdf(
        string parentTreeNumbers,
        bool nestedParentTree = false,
        string objectReference = "8 0 R",
        string annotationRect = "[10 10 20 20]",
        string annotationSubtype = "Text",
        string structureElementType = "CustomAnnot")
    {
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] /Annots [8 0 R] >>",
            "<< /Type /StructTreeRoot /K [5 0 R] /ParentTree 7 0 R /RoleMap << /CustomAnnot /Annot >> >>",
            "<< /Type /StructElem /S /Document /K [6 0 R] >>",
            $"<< /Type /StructElem /S /{structureElementType} /P 5 0 R /Alt (description) /K << /Type /OBJR /Obj {objectReference} >> >>",
            nestedParentTree ? "<< /Kids [9 0 R] >>" : $"<< /Nums {parentTreeNumbers} >>",
            $"<< /Type /Annot /Subtype /{annotationSubtype} /StructParent 4 /Contents (note) /Rect {annotationRect} >>",
            $"<< /Nums {parentTreeNumbers} >>"
        };
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[objects.Length + 1];
        for (var index = 0; index < objects.Length; index++)
        {
            offsets[index + 1] = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        for (var index = 1; index < offsets.Length; index++)
            pdf.Append($"{offsets[index]:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF");
        return pdf.ToString();
    }
}