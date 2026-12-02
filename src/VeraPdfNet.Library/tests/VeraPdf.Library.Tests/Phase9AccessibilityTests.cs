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
    public void BuiltInPdfUa1HeadingRuleRejectsAnInitialNonH1AndSkippedLevels()
    {
        var profile = PdfUa1HeadingLevelProfile();
        using var initialH2Pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /H2 /K [0] >>")));
        using var skippedLevelPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R 6 0 R",
            "<< /Type /StructElem /S /H1 /K [0] >>",
            "<< /Type /StructElem /S /H3 /K [1] >>")));

        var initialH2 = VeraPdfValidator.Validate(initialH2Pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var skippedLevel = VeraPdfValidator.Validate(skippedLevelPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal([AssertionStatus.Failed],
            initialH2.Assertions.Select(assertion => assertion.Status));
        Assert.Equal([AssertionStatus.Passed, AssertionStatus.Failed],
            skippedLevel.Assertions.Select(assertion => assertion.Status));
    }

    [Fact]
    public void BuiltInPdfUa1HeadingRuleUsesNestedStructureReadingOrder()
    {
        var profile = PdfUa1HeadingLevelProfile();
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R 6 0 R 8 0 R",
            "<< /Type /StructElem /S /H1 /K [0] >>",
            "<< /Type /StructElem /S /Div /K [7 0 R] >>",
            "<< /Type /StructElem /S /H3 /K [1] >>",
            "<< /Type /StructElem /S /H2 /K [2] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(
            [AssertionStatus.Passed, AssertionStatus.Failed, AssertionStatus.Passed],
            result.Assertions.Select(assertion => assertion.Status));
    }

    [Fact]
    public void BuiltInPdfUa1HeadingRuleResolvesRoleMappedHeadingTypes()
    {
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdfWithRoleMap(
            string.Empty,
            "5 0 R",
            "<< /Heading /H1 >>",
            "<< /Type /StructElem /S /Heading /K [0] >>")));

        var result = VeraPdfValidator.Validate(pdf, PdfUa1HeadingLevelProfile(),
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Passed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("<< /CustomGroup /Div >>", "CustomGroup", false, AssertionStatus.Passed)]
    [InlineData("<< /CustomGroup /P >>", "CustomGroup", false, AssertionStatus.Failed)]
    [InlineData("<< >>", "CustomGroup", false, AssertionStatus.Unknown)]
    [InlineData("<< /CustomGroup /Div >>", "CustomGroup", true, AssertionStatus.Passed)]
    public void StructureGroupingUsesResolvedStandardType(
        string roleMap,
        string structureType,
        bool useNamespaceRoleMap,
        AssertionStatus expected)
    {
        var profile = CreateProfile("PDStructElem", "isGrouping == true", "isGrouping");
        var pdfContent = useNamespaceRoleMap
            ? CreateRoleMappedStructurePdf(roleMap, includePdf2Namespace: true, structureType)
            : CreateStructuredPdfWithRoleMap(
                string.Empty,
                "5 0 R",
                roleMap,
                $"<< /Type /StructElem /S /{structureType} /K [0] >>");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(pdfContent));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void BuiltInPdfUa1HeadingRuleReturnsUnknownForUnresolvedStructureEvidence()
    {
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "99 0 R 5 0 R",
            "<< /Type /StructElem /S /H1 /K [0] >>")));

        var result = VeraPdfValidator.Validate(pdf, PdfUa1HeadingLevelProfile(),
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Unknown, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void BuiltInPdfUa1NoteRulesRejectDuplicateIdsAcrossNestedStructure()
    {
        var profile = PdfUa1NoteRulesProfile();
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Document /K [6 0 R 8 0 R] >>",
            "<< /Type /StructElem /S /Div /K [7 0 R] >>",
            "<< /Type /StructElem /S /Note /ID (note-1) /K [0] >>",
            "<< /Type /StructElem /S /Note /ID (note-1) /K [1] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(
            [
                AssertionStatus.Passed, AssertionStatus.Passed,
                AssertionStatus.Failed, AssertionStatus.Failed
            ],
            result.Assertions.Select(assertion => assertion.Status));
    }

    [Fact]
    public void BuiltInPdfUa1NoteRulesHonorRoleMappedNotesAndMissingIds()
    {
        var profile = PdfUa1NoteRulesProfile();
        using var mappedNotePdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateStructuredPdfWithRoleMap(
                string.Empty,
                "5 0 R",
                "<< /Remark /Note >>",
                "<< /Type /StructElem /S /Remark /ID (note-1) /K [0] >>")));
        using var missingIdPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Note /K [0] >>")));

        var mappedNote = VeraPdfValidator.Validate(mappedNotePdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var missingId = VeraPdfValidator.Validate(missingIdPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal([AssertionStatus.Passed, AssertionStatus.Passed],
            mappedNote.Assertions.Select(assertion => assertion.Status));
        Assert.Equal([AssertionStatus.Failed, AssertionStatus.Passed],
            missingId.Assertions.Select(assertion => assertion.Status));
    }

    [Fact]
    public void BuiltInPdfUa1ListRulesAcceptRoleMappedNestedListStructure()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var ruleNumbers = new HashSet<int> {17, 18, 19, 20};
        var rules = sourceProfile.Rules
            .Where(rule => rule.Id.Specification == "ISO_14289_1" &&
                           rule.Id.Clause == "7.2" &&
                           rule.Id.TestNumber is { } testNumber &&
                           ruleNumbers.Contains(testNumber))
            .ToArray();
        Assert.Equal(4, rules.Length);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            rules, sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdfWithRoleMap(
            string.Empty,
            "5 0 R",
            "<< /ListTag /L /ItemTag /LI /LabelTag /Lbl /BodyTag /LBody >>",
            "<< /Type /StructElem /S /ListTag /K [6 0 R] >>",
            "<< /Type /StructElem /S /ItemTag /P 5 0 R /K [7 0 R 8 0 R] >>",
            "<< /Type /StructElem /S /LabelTag /P 6 0 R /K [0] >>",
            "<< /Type /StructElem /S /BodyTag /P 6 0 R /K [1] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(4, result.Assertions.Count);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Theory]
    [InlineData("L", 19)]
    [InlineData("LI", 20)]
    public void BuiltInPdfUa1ListRulesRejectInvalidChildStructure(string listType, int testNumber)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == "ISO_14289_1" &&
            candidate.Id.Clause == "7.2" &&
            candidate.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /{listType} /K [6 0 R] >>",
            "<< /Type /StructElem /S /P /P 5 0 R /K [0] >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("L", 19)]
    [InlineData("LI", 20)]
    public void BuiltInPdfUa1ListRulesAcceptElementsWithoutStructureChildren(string listType, int testNumber)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == "ISO_14289_1" &&
            candidate.Id.Clause == "7.2" &&
            candidate.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            $"<< /Type /StructElem /S /{listType} >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Passed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void BuiltInPdfUa1ListRulesReturnUnknownForUnresolvedChildReferences()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == "ISO_14289_1" &&
            candidate.Id.Clause == "7.2" &&
            candidate.Id.TestNumber == 19);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /L /K 99 0 R >>")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Unknown, Assert.Single(result.Assertions).Status);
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

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/Other 5 0 R] >>", false, AssertionStatus.Failed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/Custom 5 0 R] >>", false, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/Other 6 0 R] >>", true, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/Other 99 0 R] >>", false, AssertionStatus.Unknown)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/Other 5 0 R] >>", false, AssertionStatus.Failed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/Custom 5 0 R] >>", false, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/Other 6 0 R] >>", true, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/Other 99 0 R] >>", false, AssertionStatus.Unknown)]
    public void BuiltInPdfUa2AndWtpdfRulesCheckCrossNamespaceRoleMappings(
        string profileFlavour,
        string specification,
        string roleMap,
        bool includePdf2Namespace,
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
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateRoleMappedStructurePdf(roleMap, includePdf2Namespace)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom /P >>", false, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/P 6 0 R] >>", true, AssertionStatus.Passed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< >>", false, AssertionStatus.Failed)]
    [InlineData("PDFUA_2", "ISO_14289_2", "<< /Custom [/P 99 0 R] >>", false, AssertionStatus.Unknown)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom /P >>", false, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/P 6 0 R] >>", true, AssertionStatus.Passed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< >>", false, AssertionStatus.Failed)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "<< /Custom [/P 99 0 R] >>", false, AssertionStatus.Unknown)]
    public void BuiltInPdfUa2AndWtpdfRulesResolveNamespaceRoleMappings(
        string profileFlavour,
        string specification,
        string roleMap,
        bool includePdf2Namespace,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var namespaceRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.2.4" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [namespaceRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateRoleMappedStructurePdf(roleMap, includePdf2Namespace)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Fact]
    public void PdfUa2DoesNotTreatAStandardTagInACustomNamespaceAsStandardNamespaceMembership()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_2");
        var namespaceRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == "ISO_14289_2" &&
            rule.Id.Clause == "8.2.4" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [namespaceRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateRoleMappedStructurePdf("<< >>", includePdf2Namespace: false, structureType: "P")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("<< /Custom /P >>", false, false)]
    [InlineData("<< /Custom [/P 6 0 R] >>", true, false)]
    [InlineData("<< /Custom [/Other 5 0 R] /Other [/Custom 5 0 R] >>", false, true)]
    public void PdfUa2CircularMappingRuleDetectsNamespaceRoleMapCycles(
        string roleMap,
        bool includePdf2Namespace,
        bool expectedCircularMapping)
    {
        const string profileFlavour = "PDFUA_2";
        const string specification = "ISO_14289_2";
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var namespaceRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.2.4" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [namespaceRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateRoleMappedStructurePdf(roleMap, includePdf2Namespace)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(
            expectedCircularMapping ? AssertionStatus.Failed : AssertionStatus.Passed,
            Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void StructureTypeTraversalUsesEachElementsNamespaceRoleMap()
    {
        var profile = CreateProfile(
            "PDStructElem",
            "valueS == 'Document' ? kidsStandardTypes == 'P' : true",
            "kidsStandardTypes");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdfCore(
            string.Empty,
            "6 0 R",
            "/Namespaces [5 0 R] ",
            [
                "<< /Type /Namespace /NS (urn:example:structure) /RoleMapNS << /Custom /P >> >>",
                "<< /Type /StructElem /S /Document /K [7 0 R] >>",
                "<< /Type /StructElem /S /Custom /NS 5 0 R /K [0] >>"
            ])));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void ParentStandardTypeUsesTheParentElementsNamespaceRoleMap()
    {
        var profile = CreateProfile(
            "PDStructElem",
            "valueS == 'P' ? parentStandardType == 'Div' : true",
            "parentStandardType");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateStructuredPdfCore(
            string.Empty,
            "6 0 R",
            "/Namespaces [5 0 R] ",
            [
                "<< /Type /Namespace /NS (urn:example:structure) /RoleMapNS << /CustomParent /Div >> >>",
                "<< /Type /StructElem /S /CustomParent /NS 5 0 R /K [7 0 R] >>",
                "<< /Type /StructElem /S /P /P 6 0 R /K [0] >>"
            ])));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfStructureRootRulesRequireOneDocumentAndItsPdf2Namespace(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var rootRules = sourceProfile.Rules
            .Where(rule => rule.Id.Specification == specification &&
                           rule.Id.Clause == "8.2.5.2" &&
                           rule.Id.TestNumber is 1 or 2)
            .ToArray();
        Assert.Equal(2, rootRules.Length);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            rootRules, sourceProfile.Variables);
        using var validPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreatePdfUa2StructureRootPdf("http://iso.org/pdf2/ssn", documentCount: 1)));
        using var wrongNamespacePdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreatePdfUa2StructureRootPdf("urn:example:structure", documentCount: 1)));
        using var duplicateDocumentsPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreatePdfUa2StructureRootPdf("http://iso.org/pdf2/ssn", documentCount: 2)));
        using var unresolvedChildPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateStructuredPdfCore(string.Empty, "99 0 R", string.Empty, [])));

        var valid = VeraPdfValidator.Validate(validPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var wrongNamespace = VeraPdfValidator.Validate(wrongNamespacePdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var duplicateDocuments = VeraPdfValidator.Validate(duplicateDocumentsPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var unresolvedChild = VeraPdfValidator.Validate(unresolvedChildPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal([AssertionStatus.Passed, AssertionStatus.Passed],
            valid.Assertions.Select(assertion => assertion.Status));
        Assert.Equal([AssertionStatus.Passed, AssertionStatus.Failed],
            wrongNamespace.Assertions.Select(assertion => assertion.Status));
        Assert.Equal([AssertionStatus.Failed, AssertionStatus.Passed],
            duplicateDocuments.Assertions.Select(assertion => assertion.Status));
        Assert.Equal([AssertionStatus.Unknown, AssertionStatus.Unknown],
            unresolvedChild.Assertions.Select(assertion => assertion.Status));
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    [InlineData("WTPDF_1_0_REUSE", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfSignatureGraphicRulesUseAppearanceContentAndStructureAlt(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == specification &&
            candidate.Id.Clause == "8.10.3.5" &&
            candidate.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var validPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true)));
        using var inheritedSignatureFieldPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true, inheritedFieldType: true)));
        using var missingAltPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: false)));
        using var nonSignaturePdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: false, fieldType: "Btn")));
        using var nestedFormPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true, nestedForm: true)));
        using var lineArtPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true, graphicKind: "lineart")));
        using var textPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true, graphicKind: "text")));
        using var emptyGraphicsPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: false, graphicKind: "empty")));
        using var unresolvedAppearancePdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateSignatureAppearanceGraphicPdf(includeAlt: true, unresolvedAppearance: true)));
        var configuration = new ValidatorConfiguration {RecordPasses = true};

        var valid = VeraPdfValidator.Validate(validPdf, profile, configuration);
        var inheritedSignatureField = VeraPdfValidator.Validate(
            inheritedSignatureFieldPdf, profile, configuration);
        var missingAlt = VeraPdfValidator.Validate(missingAltPdf, profile, configuration);
        var nonSignature = VeraPdfValidator.Validate(nonSignaturePdf, profile, configuration);
        var nestedForm = VeraPdfValidator.Validate(nestedFormPdf, profile, configuration);
        var lineArt = VeraPdfValidator.Validate(lineArtPdf, profile, configuration);
        var text = VeraPdfValidator.Validate(textPdf, profile, configuration);
        var emptyGraphics = VeraPdfValidator.Validate(emptyGraphicsPdf, profile, configuration);
        var unresolvedAppearance = VeraPdfValidator.Validate(
            unresolvedAppearancePdf, profile, configuration);

        var validAssertion = Assert.Single(valid.Assertions);
        Assert.True(validAssertion.Status == AssertionStatus.Passed,
            $"{validAssertion.Status}: {validAssertion.Message} {validAssertion.ErrorMessage}");
        var inheritedFieldAssertion = Assert.Single(inheritedSignatureField.Assertions);
        Assert.True(inheritedFieldAssertion.Status == AssertionStatus.Passed,
            $"{inheritedFieldAssertion.Status}: {inheritedFieldAssertion.Message}");
        Assert.Equal(AssertionStatus.Failed, Assert.Single(missingAlt.Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(nonSignature.Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(nestedForm.Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(lineArt.Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(text.Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(emptyGraphics.Assertions).Status);
        Assert.Equal(AssertionStatus.Unknown, Assert.Single(unresolvedAppearance.Assertions).Status);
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
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    [InlineData("WTPDF_1_0_REUSE", "WTPDF_1_0")]
    public void BuiltInTableRulesCheckRowSpanRegularityWithinRowGroups(
        string profileName,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileName);
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == specification &&
            candidate.Id.Clause == "8.2.5.26" &&
            candidate.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var regularTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateGroupedTablePdf(
            ("THead", new[]
            {
                new[] {CreateTableCell(rowSpan: 2), CreateTableCell()},
                new[] {CreateTableCell()}
            }),
            ("TBody", new[]
            {
                new[] {CreateTableCell(), CreateTableCell(rowSpan: 2)},
                new[] {CreateTableCell()}
            }))));
        using var irregularGroupsPdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateGroupedTablePdf(
            ("THead", new[]
            {
                new[] {CreateTableCell(rowSpan: 2), CreateTableCell()},
                Array.Empty<string>()
            }),
            ("TBody", new[]
            {
                new[] {CreateTableCell(), CreateTableCell(rowSpan: 2)},
                Array.Empty<string>()
            }))));

        var configuration = new ValidatorConfiguration {RecordPasses = true};
        var regular = VeraPdfValidator.Validate(regularTablePdf, profile, configuration);
        var irregularGroups = VeraPdfValidator.Validate(irregularGroupsPdf, profile, configuration);

        Assert.Equal(AssertionStatus.Passed, Assert.Single(regular.Assertions).Status);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(irregularGroups.Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_1", "ISO_14289_1", "7.2", 15)]
    [InlineData("PDFUA_2", "ISO_14289_2", "8.2.5.26", 1)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "8.2.5.26", 1)]
    [InlineData("WTPDF_1_0_REUSE", "WTPDF_1_0", "8.2.5.26", 1)]
    public void BuiltInTableRulesDetectIntersectingSpannedCells(
        string profileName,
        string specification,
        string clause,
        int testNumber)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileName);
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == specification &&
            candidate.Id.Clause == clause &&
            candidate.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var regularTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdfWithParentReferences(
            [
                CreateTableCell(rowSpan: 2),
                CreateTableCell()
            ],
            [
                CreateTableCell(columnSpan: 2)
            ])));
        using var intersectingTablePdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateTablePdfWithParentReferences(
            [
                CreateTableCell(rowSpan: 2),
                CreateTableCell(),
                CreateTableCell(rowSpan: 2)
            ],
            [
                CreateTableCell(columnSpan: 2)
            ])));

        var regular = VeraPdfValidator.Validate(regularTablePdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var intersecting = VeraPdfValidator.Validate(intersectingTablePdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(3, regular.Assertions.Count);
        Assert.All(regular.Assertions, assertion =>
            Assert.Equal(AssertionStatus.Passed, assertion.Status));
        Assert.Equal(4, intersecting.Assertions.Count);
        Assert.Equal(2, intersecting.Assertions.Count(assertion =>
            assertion.Status == AssertionStatus.Failed));
        Assert.Equal(2, intersecting.Assertions.Count(assertion =>
            assertion.Status == AssertionStatus.Passed));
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

    [Fact]
    public void BuiltInPdfUa1TableHeaderRuleRejectsAmbiguousDuplicateIds()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var rule = Assert.Single(sourceProfile.Rules, candidate =>
            candidate.Id.Specification == "ISO_14289_1" &&
            candidate.Id.Clause == "7.5" &&
            candidate.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [rule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateDuplicateHeaderTablePdf()));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void TableHeaderRowSpanDoesNotMakeItsIdAmbiguous()
    {
        var profile = CreateProfile("SETD", "hasConnectedHeader == true", "hasConnectedHeader");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateRowSpanHeaderTablePdf()));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.RuleId}: {assertion.Status} [{string.Join(",", assertion.ErrorArguments?.Select(arg => arg.Value) ?? [])}]")));
        Assert.Equal(AssertionStatus.Passed, Assert.Single(result.Assertions).Status);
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

    [Fact]
    public void DuplicateObjrLinksDoNotPassAnnotationAssociationRule()
    {
        var profile = CreateProfile("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAnnotationPdf(
            "[4 6 0 R]",
            structureElementKids:
            "[<< /Type /OBJR /Obj 8 0 R >> << /Type /OBJR /Obj 8 0 R >>]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void DuplicateObjrLinksAcrossStructureElementsDoNotPassAnnotationAssociationRule()
    {
        var profile = CreateProfile("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAnnotationPdf(
            "[4 6 0 R]",
            structureElementKids:
            "[<< /Type /OBJR /Obj 8 0 R >> " +
            "<< /Type /StructElem /S /Span /K << /Type /OBJR /Obj 8 0 R >> >>]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void ObjrTargetMustBeListedInPageAnnotations()
    {
        var profile = CreateProfile("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAnnotationPdf(
            "[4 6 0 R]",
            structureElementKids:
            "[<< /Type /OBJR /Obj 8 0 R >> << /Type /OBJR /Obj 10 0 R >>]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void MalformedPageAnnotationEntryMakesObjrAssociationUnknown()
    {
        var profile = CreateProfile("PDAnnot", "hasMatchingObjectReference == true", "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", malformedPageAnnotationEntry: true)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Unknown, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfAnnotationRulesRecognizeDirectAndIndirectArtifacts(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.2" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);
        using var regularAnnotationPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationFlags: 1)));
        using var directArtifactPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", structureElementType: "Artifact", annotationFlags: 1)));
        using var indirectArtifactPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", rootElementType: "ArtifactTag", annotationFlags: 1)));

        var regularAnnotation = VeraPdfValidator.Validate(regularAnnotationPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var directArtifact = VeraPdfValidator.Validate(directArtifactPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var indirectArtifact = VeraPdfValidator.Validate(indirectArtifactPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Failed, Assert.Single(regularAnnotation.Assertions).Status);
        var directAssertion = Assert.Single(directArtifact.Assertions);
        Assert.True(directAssertion.Status == AssertionStatus.Passed,
            $"{directAssertion.Status}: {directAssertion.Message} " +
            $"{string.Join(",", directAssertion.ErrorArguments?.Select(argument => argument.Value) ?? [])}");
        var indirectAssertion = Assert.Single(indirectArtifact.Assertions);
        Assert.True(indirectAssertion.Status == AssertionStatus.Passed,
            $"{indirectAssertion.Status}: {indirectAssertion.Message} " +
            $"{string.Join(",", indirectAssertion.ErrorArguments?.Select(argument => argument.Value) ?? [])}");
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfRulesRequireNoViewAnnotationsToBeArtifactsUnlessToggled(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.2" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (flags, isArtifact, expected) in new[]
                 {
                     (32L, false, AssertionStatus.Failed),
                     (32L, true, AssertionStatus.Passed),
                     (32L | 256, false, AssertionStatus.Passed),
                     (0L, false, AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationFlags: flags,
                    structureElementType: isArtifact ? "Artifact" : "CustomAnnot")));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfAnnotationRulesCompareContentsWithEnclosingAlt(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.4.2" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (contents, alt, expected) in new[]
                 {
                     ("same", "same", AssertionStatus.Passed),
                     ("different", "description", AssertionStatus.Failed),
                     (null, "description", AssertionStatus.Passed),
                     ("note", null, AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationContents: contents,
                    structureAlt: alt)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfRulesCompareMarkupRichTextWithContents(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.3" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (contents, richText, expected) in new[]
                 {
                     ("same", "same", AssertionStatus.Passed),
                     ("different", "rich text", AssertionStatus.Failed),
                     (null, "rich text", AssertionStatus.Passed),
                     ("note", null, AssertionStatus.Passed),
                     ("", "", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationContents: contents,
                    annotationRichText: richText)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfInkAnnotationRulesRequireContents(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.8" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (contents, expected) in new (string? Contents, AssertionStatus Expected)[]
                 {
                     (null, AssertionStatus.Failed),
                     ("author intent", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "Ink",
                    annotationContents: contents)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfRubberStampRulesRequireNameOrContents(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.7" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (name, contents, expected) in new (string? Name, string? Contents, AssertionStatus Expected)[]
                 {
                     (null, null, AssertionStatus.Failed),
                     ("Approved", null, AssertionStatus.Passed),
                     (null, "author intent", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "RubberStamp",
                    annotationName: name,
                    annotationContents: contents)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2", "Screen", "8.9.2.4.12", 1)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "Screen", "8.9.2.4.12", 1)]
    [InlineData("PDFUA_2", "ISO_14289_2", "3D", "8.9.2.4.19", 1)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "3D", "8.9.2.4.19", 1)]
    [InlineData("PDFUA_2", "ISO_14289_2", "RichMedia", "8.9.2.4.19", 2)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "RichMedia", "8.9.2.4.19", 2)]
    public void BuiltInPdfUa2AndWtpdfMediaAnnotationRulesRequireContents(
        string profileFlavour,
        string specification,
        string annotationSubtype,
        string clause,
        int testNumber)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == clause &&
            rule.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (contents, expected) in new (string? Contents, AssertionStatus Expected)[]
                 {
                     (null, AssertionStatus.Failed),
                     ("author intent", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: annotationSubtype,
                    annotationContents: contents)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfWidgetRuleRequiresZeroSizeWidgetsToBeArtifacts(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.13" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (rectangle, structureType, expected) in new[]
                 {
                     ("[10 10 10 10]", "CustomAnnot", AssertionStatus.Failed),
                     ("[10 10 10 10]", "Artifact", AssertionStatus.Passed),
                     ("[10 10 20 20]", "CustomAnnot", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "Widget",
                    annotationRect: rectangle,
                    structureElementType: structureType)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfPopupRuleRejectsStructuredPopupAnnotations(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.9" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Popup")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfFileAttachmentRuleValidatesAfRelationship(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.10" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (fileSpecification, expected) in new (string? FileSpecification, AssertionStatus Expected)[]
                 {
                     (null, AssertionStatus.Passed),
                     ("<< /Type /Filespec >>", AssertionStatus.Failed),
                     ("<< /Type /Filespec /AFRelationship /Data >>", AssertionStatus.Passed),
                     ("99 0 R", AssertionStatus.Unknown),
                     ("<< /Type /Filespec /AFRelationship (Data) >>", AssertionStatus.Unknown)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "FileAttachment",
                    annotationFileSpecification: fileSpecification)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfPrinterMarkRuleRequiresArtifact(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.14" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (structureType, expected) in new[]
                 {
                     ("CustomAnnot", AssertionStatus.Failed),
                     ("Artifact", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "PrinterMark",
                    structureElementType: structureType)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfWatermarkRuleRequiresAnnotOrArtifact(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.2.4.16" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);

        foreach (var (structureType, expected) in new[]
                 {
                     ("P", AssertionStatus.Failed),
                     ("Annot", AssertionStatus.Passed),
                     ("Artifact", AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    annotationSubtype: "Watermark",
                    structureElementType: structureType)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfPageTabsRuleValidatesPagesWithAnnotations(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var pageRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.9.3.3" &&
            rule.Id.TestNumber == 1);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [pageRule], sourceProfile.Variables);

        foreach (var (tabs, includeAnnotation, expected) in new (string? Tabs, bool IncludeAnnotation, AssertionStatus Expected)[]
                 {
                     (null, true, AssertionStatus.Failed),
                     ("A", true, AssertionStatus.Passed),
                     ("W", true, AssertionStatus.Passed),
                     ("S", true, AssertionStatus.Passed),
                     ("R", true, AssertionStatus.Failed),
                     (null, false, AssertionStatus.Passed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateAnnotationPdf(
                    "[4 6 0 R]",
                    pageTabs: tabs,
                    includeAnnotationOnPage: includeAnnotation)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Fact]
    public void BuiltInPdfUa1FormRuleRequiresRoleOrOneWidgetChild()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == "ISO_14289_1" &&
            rule.Id.Clause == "7.18.4" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);

        foreach (var (role, annotationSubtypes, expected) in
                 new (string? Role, string[] AnnotationSubtypes, AssertionStatus Expected)[]
                 {
                     ("button", [], AssertionStatus.Passed),
                     (null, ["Widget"], AssertionStatus.Passed),
                     (null, ["Widget", "Text"], AssertionStatus.Failed),
                     (null, ["Text"], AssertionStatus.Failed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateFormStructurePdf(role, annotationSubtypes)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    [InlineData("WTPDF_1_0_REUSE", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfFormRuleLimitsWidgetAssociations(
        string profileName,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileName);
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.10.1" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);

        foreach (var (annotationSubtypes, expected) in
                 new (string[] AnnotationSubtypes, AssertionStatus Expected)[]
                 {
                     ([], AssertionStatus.Passed),
                     (["Widget"], AssertionStatus.Passed),
                     (["Text", "Text"], AssertionStatus.Passed),
                     (["Widget", "Text"], AssertionStatus.Passed),
                     (["Widget", "Widget"], AssertionStatus.Failed)
                 })
        {
            using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
                CreateFormStructurePdf(null, annotationSubtypes)));
            var result = VeraPdfValidator.Validate(pdf, profile,
                new ValidatorConfiguration {RecordPasses = true});

            var assertion = Assert.Single(result.Assertions);
            Assert.True(assertion.Status == expected,
                $"{assertion.Status} (expected {expected}): {assertion.Message}");
        }

        using var unresolvedPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateFormStructurePdf(null, ["Widget"], unresolvedObjectReference: true)));
        var unresolvedResult = VeraPdfValidator.Validate(unresolvedPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        Assert.Equal(AssertionStatus.Unknown, Assert.Single(unresolvedResult.Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2", "Sound", "8.9.2.4.11", 1)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "Sound", "8.9.2.4.11", 1)]
    [InlineData("PDFUA_2", "ISO_14289_2", "Movie", "8.9.2.4.11", 2)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "Movie", "8.9.2.4.11", 2)]
    [InlineData("PDFUA_2", "ISO_14289_2", "TrapNet", "8.9.2.4.15", 1)]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0", "TrapNet", "8.9.2.4.15", 1)]
    public void BuiltInPdfUa2AndWtpdfRulesRejectUnsupportedAnnotationTypes(
        string profileFlavour,
        string specification,
        string annotationSubtype,
        string clause,
        int testNumber)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var annotationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == clause &&
            rule.Id.TestNumber == testNumber);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [annotationRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: annotationSubtype)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfRulesDistinguishStructureDestinations(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var destinationRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.8" &&
            rule.Id.TestNumber == 1);
        var actionRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.8" &&
            rule.Id.TestNumber == 2);
        var destinationProfile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [destinationRule], sourceProfile.Variables);
        var actionProfile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [actionRule], sourceProfile.Variables);

        using var structureDestination = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link", annotationDestination: "[6 0 R /Fit]")));
        using var pageDestination = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link", annotationDestination: "[3 0 R /Fit]")));
        using var structureGoTo = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link", annotationAction: "<< /S /GoTo /D [6 0 R /Fit] >>")));
        using var pageGoTo = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link", annotationAction: "<< /S /GoTo /D [3 0 R /Fit] >>")));
        using var structureGoToWithPageFallback = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link",
                annotationAction: "<< /S /GoTo /D [3 0 R /Fit] /SD [6 0 R /Fit] >>")));
        using var unresolvedStructureDestination = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link", annotationDestination: "[99 0 R /Fit]")));
        using var unresolvedStructureGoToWithFallback = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationPdf("[4 6 0 R]", annotationSubtype: "Link",
                structureElementType: "Link",
                annotationAction: "<< /S /GoTo /D [6 0 R /Fit] /SD [99 0 R /Fit] >>")));

        Assert.Equal(AssertionStatus.Passed, Assert.Single(VeraPdfValidator.Validate(
            structureDestination, destinationProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(VeraPdfValidator.Validate(
            pageDestination, destinationProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(VeraPdfValidator.Validate(
            structureGoTo, actionProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(VeraPdfValidator.Validate(
            pageGoTo, actionProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Passed, Assert.Single(VeraPdfValidator.Validate(
            structureGoToWithPageFallback, actionProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Unknown, Assert.Single(VeraPdfValidator.Validate(
            unresolvedStructureDestination, destinationProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
        Assert.Equal(AssertionStatus.Unknown, Assert.Single(VeraPdfValidator.Validate(
            unresolvedStructureGoToWithFallback, actionProfile,
            new ValidatorConfiguration {RecordPasses = true}).Assertions).Status);
    }

    [Theory]
    [InlineData("PDFUA_2", "ISO_14289_2")]
    [InlineData("WTPDF_1_0_ACCESSIBILITY", "WTPDF_1_0")]
    public void BuiltInPdfUa2AndWtpdfRulesSeparateLinksWithDifferentTargets(
        string profileFlavour,
        string specification)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor(profileFlavour);
        var linkRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == specification &&
            rule.Id.Clause == "8.2.5.20" &&
            rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [linkRule], sourceProfile.Variables);
        using var sameTargetPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateMultipleLinkAnnotationPdf("[6 0 R /Fit]", "[6 0 R /XYZ 10 20 0]")));
        using var differentTargetsPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateMultipleLinkAnnotationPdf("[6 0 R /Fit]", "[3 0 R /Fit]")));
        using var unresolvedTargetPdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateMultipleLinkAnnotationPdf("[6 0 R /Fit]", "[99 0 R /Fit]")));

        var sameTarget = VeraPdfValidator.Validate(sameTargetPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var differentTargets = VeraPdfValidator.Validate(differentTargetsPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});
        var unresolvedTarget = VeraPdfValidator.Validate(unresolvedTargetPdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.All(sameTarget.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
        Assert.Equal(2, differentTargets.Assertions.Count);
        Assert.All(differentTargets.Assertions, assertion => Assert.Equal(AssertionStatus.Failed, assertion.Status));
        Assert.All(unresolvedTarget.Assertions, assertion => Assert.Equal(AssertionStatus.Unknown, assertion.Status));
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

    [Theory]
    [InlineData("/N 10 0 R", 1)]
    [InlineData("/N << /On 10 0 R /Off 11 0 R >>", 2)]
    [InlineData("/N 10 0 R /D 11 0 R /R 12 0 R", 3)]
    public void AnnotationAppearanceLinksExposeFormContentAndResources(
        string appearanceEntries,
        int expectedForms)
    {
        using var document = PdfDocument.Open(new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationAppearancePdf(appearanceEntries, formCount: expectedForms))));
        var annotation = PdAnnotModelAdapter.CreateForParserValue(
            document.Pages.Single().GetAnnotations(document).Single(),
            document);

        var appearances = annotation.GetLinkedObjects("appearance");

        Assert.Equal(expectedForms, appearances.Count);
        foreach (var appearance in appearances)
        {
            Assert.IsAssignableFrom<IPDXForm>(appearance);
            var content = Assert.IsAssignableFrom<IPDContentStream>(
                Assert.Single(appearance.GetLinkedObjects("contentStream")));
            Assert.NotEmpty(content.GetLinkedObjects("operators"));
            Assert.Single(content.GetLinkedObjects("resources"));
        }
    }

    [Fact]
    public void UnresolvedAnnotationAppearanceProducesUnknownFormEvidence()
    {
        var profile = CreateProfile(
            "PDXForm",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationAppearancePdf("/N 99 0 R")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Unknown, Assert.Single(result.Assertions).Status);
    }

    [Theory]
    [InlineData(null, AssertionStatus.Passed)]
    [InlineData("/N 10 0 R", AssertionStatus.Failed)]
    public void PdfUa1FormRuleIncludesAnnotationAppearanceXObjects(
        string? secondAppearanceEntries,
        AssertionStatus expected)
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var formRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Clause == "7.20" && rule.Id.TestNumber == 2);
        var profile = ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [formRule], sourceProfile.Variables);
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationAppearancePdf("/N 10 0 R", secondAppearanceEntries: secondAppearanceEntries)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
        Assert.Equal(expected == AssertionStatus.Passed, result.IsCompliant);
    }

    [Theory]
    [InlineData("/Span << /MCID 0 >> BDC EMC", AssertionStatus.Passed)]
    [InlineData("/Span << /MCID 1 >> BDC EMC", AssertionStatus.Failed)]
    public void AppearanceFormParentTreeValidationUsesAppearanceStreamIdentity(
        string formContent,
        AssertionStatus expected)
    {
        var profile = CreateProfile(
            "PDXForm",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationAppearancePdf("/N 10 0 R", formContent)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(expected, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void AppearanceFormConsistencyResolvesInheritedNamedProperties()
    {
        var profile = CreateProfile(
            "PDXForm",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(
            CreateAnnotationAppearancePdf(
                "/N 10 0 R",
                "/Span /P BDC EMC",
                useInheritedNamedProperties: true)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.Equal(AssertionStatus.Passed, Assert.Single(result.Assertions).Status);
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

    [Theory]
    [InlineData("[4 6 0 R 4 6 0 R]")]
    [InlineData("[4 6 0 R 5]")]
    [InlineData("[5 6 0 R 4 6 0 R]")]
    public void MalformedParentTreeDoesNotPassAnnotationObjectReferenceRule(string parentTreeNumbers)
    {
        var profile = CreateProfile("PDAnnot",
            "hasMatchingObjectReference == true",
            "hasMatchingObjectReference");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateAnnotationPdf(parentTreeNumbers)));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void DuplicatePageContentMcidsFailParentTreeConsistency()
    {
        var profile = CreateProfile(
            "PDPage",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePageMarkedContentPdf(
            "/Span << /MCID 0 >> BDC EMC /Span << /MCID 0 >> BDC EMC",
            "<< /Type /MCR /Pg 3 0 R /MCID 0 >>",
            "[6 0 R]")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    [Fact]
    public void DuplicateFormContentMcidsFailParentTreeConsistency()
    {
        var profile = CreateProfile(
            "PDXForm",
            "hasConsistentParentTreeMcids == true",
            "hasConsistentParentTreeMcids");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreateFormParentTreePdf(
            1,
            1,
            0,
            "/Span << /MCID 0 >> BDC EMC /Span << /MCID 0 >> BDC EMC")));

        var result = VeraPdfValidator.Validate(pdf, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Equal(AssertionStatus.Failed, Assert.Single(result.Assertions).Status);
    }

    private static ValidationProfile CreateProfile(string objectName, string test, string argument) =>
        CreateProfile((objectName, test, argument));

    private static ValidationProfile PdfUa1HeadingLevelProfile()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var headingRule = Assert.Single(sourceProfile.Rules, rule =>
            rule.Id.Specification == "ISO_14289_1" &&
            rule.Id.Clause == "7.4.2" &&
            rule.Id.TestNumber == 1);
        return ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            [headingRule], sourceProfile.Variables);
    }

    private static ValidationProfile PdfUa1NoteRulesProfile()
    {
        var sourceProfile = VeraPdfValidator.ProfileFor("PDFUA_1");
        var noteRules = sourceProfile.Rules
            .Where(rule => rule.Id.Specification == "ISO_14289_1" &&
                           rule.Id.Clause == "7.9" &&
                           rule.Id.TestNumber is 1 or 2)
            .ToArray();
        Assert.Equal(2, noteRules.Length);
        return ValidationProfile.Create(
            sourceProfile.Flavour!, sourceProfile.Details!, sourceProfile.Hash!,
            noteRules, sourceProfile.Variables);
    }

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
        => CreateStructuredPdfCore(catalogEntries, rootKids, string.Empty, elements);

    private static string CreateStructuredPdfWithRoleMap(
        string catalogEntries,
        string rootKids,
        string roleMap,
        params string[] elements) =>
        CreateStructuredPdfCore(catalogEntries, rootKids, $"/RoleMap {roleMap} ", elements);

    private static string CreatePdfUa2StructureRootPdf(string namespaceUri, int documentCount)
    {
        var childReferences = string.Join(" ",
            Enumerable.Range(6, documentCount).Select(objectNumber => $"{objectNumber} 0 R"));
        var elements = new List<string>
        {
            $"<< /Type /Namespace /NS ({namespaceUri}) >>"
        };
        elements.AddRange(Enumerable.Range(0, documentCount)
            .Select(_ => "<< /Type /StructElem /S /Document /NS 5 0 R /K [0] >>"));
        return CreateStructuredPdfCore(
            string.Empty, childReferences, "/Namespaces [5 0 R] ", elements.ToArray());
    }

    private static string CreateRoleMappedStructurePdf(
        string roleMap,
        bool includePdf2Namespace,
        string structureType = "Custom")
    {
        var elements = new List<string>
        {
            $"<< /Type /Namespace /NS (urn:example:structure) /RoleMapNS {roleMap} >>"
        };
        var namespaces = "/Namespaces [5 0 R";
        if (includePdf2Namespace)
        {
            elements.Add("<< /Type /Namespace /NS (http://iso.org/pdf2/ssn) >>");
            namespaces += " 6 0 R";
        }

        elements.Add($"<< /Type /StructElem /S /{structureType} /NS 5 0 R /K [0] >>");
        namespaces += "] ";

        return CreateStructuredPdfCore(
            string.Empty,
            $"{4 + elements.Count} 0 R",
            namespaces,
            elements.ToArray());
    }

    private static string CreateStructuredPdfCore(
        string catalogEntries,
        string rootKids,
        string structureRootEntries,
        string[] elements)
    {
        var objects = new List<string>
        {
            $"1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R {catalogEntries} >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] >>\nendobj\n",
            $"4 0 obj\n<< /Type /StructTreeRoot {structureRootEntries}/K [{rootKids}] >>\nendobj\n"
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

    private static string CreateMultipleLinkAnnotationPdf(string firstDestination, string secondDestination) =>
        BuildPdf(
        [
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] /Annots [8 0 R 9 0 R] >>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [5 0 R] /ParentTree 7 0 R >>\nendobj\n",
            "5 0 obj\n<< /Type /StructElem /S /Document /K [6 0 R] >>\nendobj\n",
            "6 0 obj\n<< /Type /StructElem /S /Link /P 5 0 R /K [" +
            "<< /Type /OBJR /Obj 8 0 R >> << /Type /OBJR /Obj 9 0 R >>] >>\nendobj\n",
            "7 0 obj\n<< /Nums [4 6 0 R 5 6 0 R] >>\nendobj\n",
            $"8 0 obj\n<< /Type /Annot /Subtype /Link /StructParent 4 /Dest {firstDestination} /Rect [10 10 20 20] >>\nendobj\n",
            $"9 0 obj\n<< /Type /Annot /Subtype /Link /StructParent 5 /Dest {secondDestination} /Rect [30 30 40 40] >>\nendobj\n"
        ]);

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

    private static string CreateTablePdfWithParentReferences(params string[][] rows)
    {
        const int tableObjectNumber = 5;
        var firstRowObjectNumber = tableObjectNumber + 1;
        var firstCellObjectNumber = firstRowObjectNumber + rows.Length;
        var rowEntries = rows.Select((cells, rowIndex) =>
        {
            var rowObjectNumber = firstRowObjectNumber + rowIndex;
            var firstCellIndex = rows.Take(rowIndex).Sum(previousRow => previousRow.Length);
            var cellReferences = Enumerable.Range(firstCellObjectNumber + firstCellIndex, cells.Length)
                .Select(objectNumber => $"{objectNumber} 0 R");
            return $"<< /Type /StructElem /S /TR /P {tableObjectNumber} 0 R " +
                   $"/K [{string.Join(" ", cellReferences)}] >>";
        }).ToArray();
        var cellEntries = rows.SelectMany((cells, rowIndex) =>
            cells.Select(cell => cell.Replace(
                "/K [0]",
                $"/P {firstRowObjectNumber + rowIndex} 0 R /K [0]",
                StringComparison.Ordinal)));
        var tableEntry = $"<< /Type /StructElem /S /Table /K [" +
                         $"{string.Join(" ", Enumerable.Range(firstRowObjectNumber, rows.Length).Select(number => $"{number} 0 R"))}] >>";
        return CreateStructuredPdf(string.Empty, $"{tableObjectNumber} 0 R",
            [tableEntry, .. rowEntries, .. cellEntries]);
    }

    private static string CreateGroupedTablePdf(params (string Type, string[][] Rows)[] groups)
    {
        const int tableObjectNumber = 5;
        var firstGroupObjectNumber = tableObjectNumber + 1;
        var firstRowObjectNumber = firstGroupObjectNumber + groups.Length;
        var rowObjectNumbers = new int[groups.Length][];
        var nextRowObjectNumber = firstRowObjectNumber;
        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
        {
            rowObjectNumbers[groupIndex] =
                Enumerable.Range(nextRowObjectNumber, groups[groupIndex].Rows.Length).ToArray();
            nextRowObjectNumber += groups[groupIndex].Rows.Length;
        }

        var firstCellObjectNumber = nextRowObjectNumber;
        var nextCellObjectNumber = firstCellObjectNumber;
        var groupEntries = groups.Select((group, groupIndex) =>
                $"<< /Type /StructElem /S /{group.Type} /P {tableObjectNumber} 0 R " +
                $"/K [{string.Join(" ", rowObjectNumbers[groupIndex].Select(number => $"{number} 0 R"))}] >>")
            .ToArray();
        var rowEntries = new List<string>();
        var cellEntries = new List<string>();
        for (var groupIndex = 0; groupIndex < groups.Length; groupIndex++)
        {
            for (var rowIndex = 0; rowIndex < groups[groupIndex].Rows.Length; rowIndex++)
            {
                var cells = groups[groupIndex].Rows[rowIndex];
                var cellReferences = Enumerable.Range(nextCellObjectNumber, cells.Length)
                    .Select(number => $"{number} 0 R");
                rowEntries.Add(
                    $"<< /Type /StructElem /S /TR /P {firstGroupObjectNumber + groupIndex} 0 R " +
                    $"/K [{string.Join(" ", cellReferences)}] >>");
                cellEntries.AddRange(cells.Select(cell => cell.Replace(
                    "/K [0]",
                    $"/P {rowObjectNumbers[groupIndex][rowIndex]} 0 R /K [0]",
                    StringComparison.Ordinal)));
                nextCellObjectNumber += cells.Length;
            }
        }

        var tableEntry = $"<< /Type /StructElem /S /Table /K [" +
                         $"{string.Join(" ", Enumerable.Range(firstGroupObjectNumber, groups.Length).Select(number => $"{number} 0 R"))}] >>";
        return CreateStructuredPdf(string.Empty, $"{tableObjectNumber} 0 R",
            [tableEntry, .. groupEntries, .. rowEntries, .. cellEntries]);
    }

    private static string CreateHeaderTablePdf(string headerId, string headers) =>
        CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Table /K [6 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [7 0 R 8 0 R] >>",
            $"<< /Type /StructElem /S /TH /P 6 0 R {HeaderIdEntry(headerId)}/K [0] >>",
            $"<< /Type /StructElem /S /TD /P 6 0 R {HeadersEntry(headers)}/K [1] >>");

    private static string CreateDuplicateHeaderTablePdf() =>
        CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Table /K [6 0 R 7 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [8 0 R 9 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [10 0 R] >>",
            $"<< /Type /StructElem /S /TH /P 6 0 R {HeaderIdEntry("(H1)")}/K [0] >>",
            $"<< /Type /StructElem /S /TH /P 6 0 R {HeaderIdEntry("(H1)")}/K [0] >>",
            $"<< /Type /StructElem /S /TD /P 7 0 R {HeadersEntry("[(H1)]")}/K [1] >>");

    private static string CreateRowSpanHeaderTablePdf() =>
        CreateStructuredPdf(
            string.Empty,
            "5 0 R",
            "<< /Type /StructElem /S /Table /K [6 0 R 7 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [8 0 R] >>",
            "<< /Type /StructElem /S /TR /P 5 0 R /K [9 0 R] >>",
            $"<< /Type /StructElem /S /TH /P 6 0 R {HeaderIdEntry("(H1)")}/A << /O /Table /RowSpan 2 >> /K [0] >>",
            $"<< /Type /StructElem /S /TD /P 7 0 R {HeadersEntry("[(H1)]")}/K [1] >>");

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
        int markedContentReferenceId,
        string formContent = "/Span << /MCID 0 >> BDC EMC")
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
                formContent),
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

    private static string CreateSignatureAppearanceGraphicPdf(
        bool includeAlt,
        string fieldType = "Sig",
        bool nestedForm = false,
        bool unresolvedAppearance = false,
        string graphicKind = "image",
        bool inheritedFieldType = false)
    {
        var appearanceReference = unresolvedAppearance ? "99 0 R" : "10 0 R";
        var fieldParentObjectNumber = nestedForm ? 12 : 11;
        var fieldEntries = inheritedFieldType
            ? $"/Parent {fieldParentObjectNumber} 0 R "
            : $"/FT /{fieldType} ";
        var altEntry = includeAlt ? "/Alt (signature graphic) " : string.Empty;
        var structureContent = nestedForm
            ? "<< /Type /MCR /Stm 9 0 R /MCID 0 >>"
            : "<< /Type /MCR /Stm 10 0 R /MCID 0 >>";
        var parentTreeKey = nestedForm ? 9 : 10;
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] /Annots [8 0 R] >>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [5 0 R] /ParentTree 7 0 R >>\nendobj\n",
            "5 0 obj\n<< /Type /StructElem /S /Document /K [6 0 R] >>\nendobj\n",
            $"6 0 obj\n<< /Type /StructElem /S /Figure /P 5 0 R {altEntry}/K [{structureContent}] >>\nendobj\n",
            $"7 0 obj\n<< /Nums [4 6 0 R {parentTreeKey} [6 0 R]] >>\nendobj\n",
            $"8 0 obj\n<< /Type /Annot /Subtype /Widget {fieldEntries}/StructParent 4 " +
            $"/AP << /N {appearanceReference} >> /Rect [10 10 20 20] >>\nendobj\n"
        };

        if (nestedForm)
        {
            objects.Add(CreateStreamObject(
                9,
                "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /StructParents 9 " +
                "/Resources << /XObject << /Im 11 0 R >> >>",
                "/Span << /MCID 0 >> BDC /Im Do EMC"));
            objects.Add(CreateStreamObject(
                10,
                "/Type /XObject /Subtype /Form /BBox [0 0 10 10] " +
                "/Resources << /XObject << /Nested 9 0 R >> >>",
                "/Nested Do"));
            objects.Add(CreateStreamObject(
                11,
                "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray " +
                "/BitsPerComponent 8",
                "x"));
        }
        else
        {
            var formContent = graphicKind switch
            {
                "lineart" => "/Span << /MCID 0 >> BDC 0 0 m 10 10 l S EMC",
                "text" => "/Span << /MCID 0 >> BDC BT (x) Tj ET EMC",
                "empty" => "/Span << /MCID 0 >> BDC BT () Tj ET 0 0 m n S EMC",
                _ => "/Span << /MCID 0 >> BDC /Im Do EMC"
            };
            var formResources = graphicKind == "image"
                ? "/Resources << /XObject << /Im 9 0 R >> >>"
                : "/Resources << >>";
            objects.Add(CreateStreamObject(
                9,
                "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray " +
                "/BitsPerComponent 8",
                "x"));
            objects.Add(CreateStreamObject(
                10,
                $"/Type /XObject /Subtype /Form /BBox [0 0 10 10] /StructParents 10 {formResources}",
                formContent));
        }

        if (inheritedFieldType)
            objects.Add($"{fieldParentObjectNumber} 0 obj\n<< /FT /Sig >>\nendobj\n");

        return BuildPdf(objects);
    }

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

    private static string CreateFormStructurePdf(
        string? roleAttribute,
        IReadOnlyList<string> annotationSubtypes,
        bool unresolvedObjectReference = false)
    {
        const int firstObjectReferenceNumber = 7;
        var firstAnnotationNumber = firstObjectReferenceNumber + annotationSubtypes.Count;
        var objectReferenceNumbers = Enumerable.Range(
            firstObjectReferenceNumber, annotationSubtypes.Count);
        var annotationNumbers = Enumerable.Range(firstAnnotationNumber, annotationSubtypes.Count);
        var roleEntry = roleAttribute is null
            ? string.Empty
            : $"/A << /O /Form /Role ({roleAttribute}) >> ";
        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            $"3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] " +
            $"/Annots [{string.Join(" ", annotationNumbers.Select(number => $"{number} 0 R"))}] >>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [5 0 R] >>\nendobj\n",
            "5 0 obj\n<< /Type /StructElem /S /Document /K [6 0 R] >>\nendobj\n",
            $"6 0 obj\n<< /Type /StructElem /S /Form /P 5 0 R {roleEntry}" +
            $"/K [{string.Join(" ", objectReferenceNumbers.Select(number => $"{number} 0 R"))}] >>\nendobj\n"
        };
        objects.AddRange(annotationSubtypes.Select((_, index) =>
            $"{firstObjectReferenceNumber + index} 0 obj\n" +
            $"<< /Type /OBJR /Obj " +
            $"{(unresolvedObjectReference && index == 0 ? 99 : firstAnnotationNumber + index)} 0 R >>\nendobj\n"));
        objects.AddRange(annotationSubtypes.Select((subtype, index) =>
            $"{firstAnnotationNumber + index} 0 obj\n" +
            $"<< /Type /Annot /Subtype /{subtype} >>\nendobj\n"));

        return BuildPdf(objects);
    }

    private static string CreateAnnotationAppearancePdf(
        string appearanceEntries,
        string formContent = "/Span << /MCID 0 >> BDC EMC",
        int formCount = 1,
        string? secondAppearanceEntries = null,
        bool useInheritedNamedProperties = false)
    {
        var annotationNumbers = secondAppearanceEntries is null
            ? new[] {8}
            : new[] {8, 9};
        var formNumbers = Enumerable.Range(10, formCount).ToArray();
        var structureKids = annotationNumbers
            .Select(number => $"<< /Type /OBJR /Obj {number} 0 R >>")
            .Concat(formNumbers.Select(number =>
                $"<< /Type /MCR /Stm {number} 0 R /MCID 0 >>"));
        var parentTreeNumbers = new List<string> {"4 6 0 R"};
        if (secondAppearanceEntries is not null)
            parentTreeNumbers.Add("5 6 0 R");
        parentTreeNumbers.AddRange(formNumbers.Select((_, index) =>
            $"{10 + index} [6 0 R]"));
        var pageResources = useInheritedNamedProperties
            ? "/Resources << /Properties << /P << /MCID 0 >> >> >> "
            : "";
        var formResources = useInheritedNamedProperties
            ? ""
            : "/Resources << /Properties << /P << /MCID 0 >> >> >> ";

        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            $"3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] " +
            $"{pageResources}/Annots [{string.Join(" ", annotationNumbers.Select(number => $"{number} 0 R"))}] >>\nendobj\n",
            "4 0 obj\n<< /Type /StructTreeRoot /K [5 0 R] /ParentTree 7 0 R >>\nendobj\n",
            "5 0 obj\n<< /Type /StructElem /S /Document /K [6 0 R] >>\nendobj\n",
            $"6 0 obj\n<< /Type /StructElem /S /Span /P 5 0 R /K " +
            $"[{string.Join(" ", structureKids)}] >>\nendobj\n",
            $"7 0 obj\n<< /Nums [{string.Join(" ", parentTreeNumbers)}] >>\nendobj\n",
            $"8 0 obj\n<< /Type /Annot /Subtype /Text /StructParent 4 " +
            $"/AP << {appearanceEntries} >> /Rect [10 10 20 20] >>\nendobj\n"
        };
        if (secondAppearanceEntries is not null)
            objects.Add(
                $"9 0 obj\n<< /Type /Annot /Subtype /Text /StructParent 5 " +
                $"/AP << {secondAppearanceEntries} >> /Rect [30 30 40 40] >>\nendobj\n");
        else
            objects.Add("9 0 obj\n<< >>\nendobj\n");

        objects.AddRange(formNumbers.Select((number, index) =>
            CreateStreamObject(
                number,
                $"/Type /XObject /Subtype /Form /BBox [0 0 10 10] " +
                $"/StructParents {10 + index} {formResources}",
                formContent)));
        return BuildPdf(objects);
    }

    private static string CreateAnnotationPdf(
        string parentTreeNumbers,
        bool nestedParentTree = false,
        string objectReference = "8 0 R",
        string annotationRect = "[10 10 20 20]",
        string annotationSubtype = "Text",
        string structureElementType = "CustomAnnot",
        string rootElementType = "Document",
        long annotationFlags = 0,
        string? annotationContents = "note",
        string? structureAlt = "description",
        string? annotationDestination = null,
        string? annotationAction = null,
        string? annotationRichText = null,
        string? annotationName = null,
        string? annotationFileSpecification = null,
        string? pageTabs = null,
        bool includeAnnotationOnPage = true,
        string? structureElementKids = null,
        bool malformedPageAnnotationEntry = false)
    {
        var flagEntry = annotationFlags == 0 ? string.Empty : $"/F {annotationFlags} ";
        var nameEntry = annotationName is null ? string.Empty : $"/Name /{annotationName} ";
        var contentsEntry = annotationContents is null ? string.Empty : $"/Contents ({annotationContents}) ";
        var richTextEntry = annotationRichText is null ? string.Empty : $"/RC ({annotationRichText}) ";
        var altEntry = structureAlt is null ? string.Empty : $"/Alt ({structureAlt}) ";
        var destinationEntry = annotationDestination is null ? string.Empty : $"/Dest {annotationDestination} ";
        var actionEntry = annotationAction is null ? string.Empty : $"/A {annotationAction} ";
        var fileSpecificationEntry = annotationFileSpecification is null
            ? string.Empty
            : $"/FS {annotationFileSpecification} ";
        var pageTabsEntry = pageTabs is null ? string.Empty : $"/Tabs /{pageTabs} ";
        var pageAnnotationsEntry = !includeAnnotationOnPage
            ? string.Empty
            : malformedPageAnnotationEntry
                ? "/Annots [8 0 R 11 0 R] "
                : "/Annots [8 0 R] ";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R /StructTreeRoot 4 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] {pageTabsEntry}{pageAnnotationsEntry}>>",
            "<< /Type /StructTreeRoot /K [5 0 R] /ParentTree 7 0 R /RoleMap << /CustomAnnot /Annot /ArtifactTag /Artifact >> >>",
            $"<< /Type /StructElem /S /{rootElementType} /K [6 0 R] >>",
            $"<< /Type /StructElem /S /{structureElementType} /P 5 0 R {altEntry}/K " +
            $"{structureElementKids ?? $"<< /Type /OBJR /Obj {objectReference} >>"} >>",
            nestedParentTree ? "<< /Kids [9 0 R] >>" : $"<< /Nums {parentTreeNumbers} >>",
            $"<< /Type /Annot /Subtype /{annotationSubtype} /StructParent 4 {flagEntry}{nameEntry}{contentsEntry}{richTextEntry}{destinationEntry}{actionEntry}{fileSpecificationEntry}/Rect {annotationRect} >>",
            $"<< /Nums {parentTreeNumbers} >>",
            "<< /Type /Annot /Subtype /Text /StructParent 5 /Rect [30 30 40 40] >>",
            "42"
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