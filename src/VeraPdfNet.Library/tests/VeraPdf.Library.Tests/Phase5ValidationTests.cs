using System.Text;
using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;

namespace VeraPdf.Library.Tests;

public class Phase5ValidationTests
{
    [Fact]
    public void NativeValidatorEvaluatesRepresentativeRulesAgainstRealPdf()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Phase 5 test", null, null, null),
            "hash",
            [
                Rule("CosDocument", "headerOffset == 0", "header offset"),
                Rule("CosDocument", @"headerOffset == 0 && /%PDF-\d\.\d/.test(header)", "header regex"),
                Rule("CosDocument", "true || false", "boolean or"),
                Rule("CosDocument", "nrIndirects > 0", "indirect count"),
                Rule("CosTrailer", "isEncrypted != true", "not encrypted"),
                Rule("PDPage", "Tabs.indexOf('S') == 0", "string index"),
                Rule("PDPage", "/S/.search(Tabs) == 0", "regex search"),
                Rule("CosDocument", "Math.abs(nrIndirects - nrIndirects) == 0", "math abs")
            ],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.Equal(8, result.TotalAssertions);
        Assert.Equal(8, result.Assertions.Count);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
        Assert.Null(result.FailedChecks);
    }

    [Fact]
    public void NativeValidatorPreservesFailedAndUnknownResults()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Phase 5 test", null, null, null),
            "hash",
            [
                Rule("CosDocument", "nrIndirects == 999", "failure"),
                Rule("CosPage", "unknownProperty == true", "unsupported object"),
                Rule("CosDocument", "nrIndirects ?? 1", "unsupported syntax")
            ],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Contains(result.Assertions, assertion => assertion.Status == AssertionStatus.Failed);
        Assert.Contains(result.Assertions, assertion => assertion.Status == AssertionStatus.Unknown);
        Assert.NotEmpty(result.FailedChecks!);
    }

    [Fact]
    public void NativeValidatorExecutesStringAndArrayProfileConstructs()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Array expressions", null, null, null),
            "hash",
            [
                Rule("PDPage", "Tabs.split('&').filter(elem => elem == 'S').length == 1", "split filter"),
                Rule("PDPage", "Tabs.split('&').findIndex(elem => elem == 'S') == 0", "find index"),
                Rule("PDPage", "Tabs.split('&').slice(0).toString() == 'S'", "slice tostring"),
                Rule("PDPage", "Tabs.contains('S') == true", "string contains"),
                Rule("PDPage", "Tabs.length() == 1", "string length call")
            ],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.Equal(5, result.Assertions.Count);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void NativeValidatorExecutesBitwiseArraysAndStrictEquality()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Expression constructs", null, null, null),
            "hash",
            [
                Rule("CosDocument", "(4 & 6) == 4", "bitwise and"),
                Rule("CosDocument", "(4 | 1) == 5", "bitwise or"),
                Rule("CosDocument", "[1, 2, 3].filter(x => x > 1).length == 2", "array literal"),
                Rule("CosDocument", "1 === 1", "strict equality")
            ],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant,
            string.Join(" | ", result.Assertions.Select(assertion =>
                $"{assertion.Status}: {assertion.Message}")));
        Assert.Equal(4, result.Assertions.Count);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void AllBundledProfilesTraverseAgainstMinimalPdfWithoutThrowing()
    {
        using var inputBytes = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        foreach (var name in BuiltInProfiles.Names)
        {
            var profile = BuiltInProfiles.Read(name);
            using var input = new MemoryStream(inputBytes.ToArray(), writable: false);
            var result = VeraPdfValidator.Validate(input, profile,
                new ValidatorConfiguration
                {
                    RecordPasses = false,
                    MaxFails = 25,
                    MaxDisplayedFailedChecks = 25
                });

            Assert.True(result.TotalAssertions >= 0, name);
            Assert.NotNull(result.Profile);
        }
    }

    [Fact]
    public void NativeValidatorEnforcesExpressionOperationBudget()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Expression budget", null, null, null),
            "hash",
            [Rule("CosDocument", "1 + 1 == 2", "budget")],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration
            {
                RecordPasses = true,
                MaxExpressionOperations = 1
            });

        Assert.Contains(result.Assertions,
            assertion => assertion.Status == AssertionStatus.Unknown &&
                         assertion.Message!.Contains("operation budget"));
    }

    [Fact]
    public void NativeValidatorAppliesObjectScopedVariables()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Variable test", null, null, null),
            "hash",
            [
                Rule("CosDocument", "nrIndirects >= minimumIndirects", "minimum indirects")
            ],
            [
                new Variable("minimumIndirects", "CosDocument", "1", "3")
            ]);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant);
        Assert.All(result.Assertions, assertion => Assert.Equal(AssertionStatus.Passed, assertion.Status));
    }

    [Fact]
    public void NativeValidatorEvaluatesDeferredRulesAfterImmediateRules()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Deferred rule test", null, null, null),
            "hash",
            [
                Rule("CosDocument", "headerOffset == 0", "deferred", true, 2),
                Rule("CosDocument", "nrIndirects > 0", "immediate", false, 1)
            ],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.True(result.IsCompliant);
        Assert.Equal(2, result.Assertions.Count);
        Assert.Equal("immediate", result.Assertions[0].RuleId.Clause);
        Assert.Equal("deferred", result.Assertions[1].RuleId.Clause);
    }

    [Fact]
    public void EncryptedTrailerFailsNativeRuleAsIsEncrypted()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Encryption test", null, null, null),
            "hash",
            [Rule("CosTrailer", "isEncrypted != true", "not encrypted")],
            []);
        var pdf = CreateEncryptedPdf();
        using var input = new MemoryStream(Encoding.ASCII.GetBytes(pdf));
        var result = VeraPdfValidator.Validate(input, profile,
            new ValidatorConfiguration {RecordPasses = true});

        Assert.False(result.IsCompliant);
        Assert.Contains(result.Assertions,
            assertion => assertion.Status == AssertionStatus.Failed);
    }

    [Fact]
    public void MalformedPdfIsNotReportedCompliant()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Phase 5 test", null, null, null),
            "hash",
            [Rule("CosDocument", "headerOffset == 0", "header offset")],
            []);

        using var input = new MemoryStream(Encoding.ASCII.GetBytes("not a PDF"));
        Assert.ThrowsAny<Exception>(() => VeraPdfValidator.Validate(input, profile));
    }

    private static Rule Rule(
        string objectName,
        string test,
        string description,
        bool? deferred = null,
        int testNumber = 1) =>
        new(
            new RuleId("TEST", description, testNumber),
            objectName,
            deferred,
            null,
            description,
            test,
            new ErrorDetails("failed", []),
            []);

    private static string CreateEncryptedPdf()
    {
        var prefix = "%PDF-1.7\n";
        var catalog = "1 0 obj\n<< /Type /Catalog >>\nendobj\n";
        var encrypt = "2 0 obj\n<< /Filter /Standard /V 1 /R 2 >>\nendobj\n";
        var pdf = prefix + catalog + encrypt;
        var xrefOffset = Encoding.ASCII.GetByteCount(pdf);
        pdf += "xref\n0 3\n" +
               "0000000000 65535 f \n" +
               $"{Encoding.ASCII.GetByteCount(prefix):0000000000} 00000 n \n" +
               $"{Encoding.ASCII.GetByteCount(prefix + catalog):0000000000} 00000 n \n" +
               "trailer\n<< /Size 3 /Encrypt 2 0 R /Root 1 0 R >>\n" +
               $"startxref\n{xrefOffset}\n%%EOF";
        return pdf;
    }

    private static string CreatePdf()
    {
        var objects = new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 200] /Tabs /S >>\nendobj\n"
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