using System.Text.Json;
using VeraPdf.Library.Compatibility;
using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;

namespace VeraPdf.Library.Tests;

public class FullPortInventoryTests
{
    [Fact]
    public void InventoryCoversEveryBundledProfileAndItsRuleObjects()
    {
        var inventory = FullPortInventory.Build();

        Assert.Equal(15, inventory.ProfileCount);
        Assert.Equal(inventory.Profiles.Sum(profile => profile.RuleCount), inventory.RuleCount);
        Assert.True(inventory.ObjectFamilyCount > 100);
        Assert.Contains(inventory.Objects,
            item => item.ObjectName == "CosDocument" && item.RuleCount > 0);
        Assert.Contains(inventory.Objects,
            item => item.ObjectName == "PDStructElem" && item.RuleCount > 0);
        Assert.Contains(inventory.Objects,
            item => item.ObjectName == "PDPage" && item.RuleCount > 0);
    }

    [Fact]
    public void InventoryExportsMachineReadableJson()
    {
        var json = FullPortInventory.ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("1190d874f084864fd23dc145fc44e55e36b20c52",
            root.GetProperty("referenceSnapshot").GetString());
        Assert.Equal(15, root.GetProperty("profileCount").GetInt32());
        Assert.True(root.GetProperty("ruleCount").GetInt32() > 1000);
        Assert.True(root.GetProperty("objectFamilyCount").GetInt32() > 100);
        Assert.True(root.GetProperty("objects").GetArrayLength() > 100);
        Assert.True(root.GetProperty("executableObjectNames").GetArrayLength() > 0);
        Assert.True(root.GetProperty("missingExecutableObjectNames").GetArrayLength() > 0);
        Assert.True(root.GetProperty("referenceComponents").GetArrayLength() >= 6);
        Assert.True(root.GetProperty("workstreams").GetArrayLength() >= 9);
    }

    [Fact]
    public void InventoryReportsMissingExecutableObjectFamilies()
    {
        var inventory = FullPortInventory.Build();

        Assert.Contains("CosXRef", inventory.MissingExecutableObjectNames);
        Assert.Contains("PDType0Font", inventory.MissingExecutableObjectNames);
        Assert.Contains("PDStructElem", inventory.ExecutableObjectNames);
        Assert.True(inventory.MissingExecutableObjectNames.Count > 100);
    }

    [Fact]
    public void InventoryWorkstreamsHaveOwnersAndExitCriteria()
    {
        var inventory = FullPortInventory.Build();

        Assert.NotEmpty(inventory.Workstreams);
        Assert.All(inventory.Workstreams, workstream =>
        {
            Assert.False(string.IsNullOrWhiteSpace(workstream.Name));
            Assert.False(string.IsNullOrWhiteSpace(workstream.Owner));
            Assert.False(string.IsNullOrWhiteSpace(workstream.ExitCriterion));
        });
        Assert.Contains(inventory.Workstreams,
            workstream => workstream.Name == "Freeze compatibility inventory"
                && workstream.Status == CompatibilityStatus.Complete);
    }

    [Fact]
    public void InventoryReportsNativeAccessibilityWorkAsPartial()
    {
        var inventory = FullPortInventory.Build();

        Assert.Contains(inventory.ReferenceComponents,
            component => component.Name == "wcag-validation"
                         && component.Status == CompatibilityStatus.Partial);
        Assert.Contains(inventory.Workstreams,
            workstream => workstream.Name == "Complete PDF/UA and WTPDF/WCAG validation"
                          && workstream.Status == CompatibilityStatus.Partial);
    }

    [Fact]
    public void DifferentialCorpusManifestHasValidRowsAndCategories()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "full-port-corpus.tsv");
        var lines = File.ReadAllLines(path);
        Assert.Equal(
            "id	category	expected	provenance	fixture",
            lines[0]);

        var rows = lines.Skip(1)
            .Select(line => line.Split('\t'))
            .ToArray();
        Assert.NotEmpty(rows);
        Assert.All(rows, fields =>
        {
            Assert.Equal(5, fields.Length);
            Assert.False(string.IsNullOrWhiteSpace(fields[0]));
            Assert.False(string.IsNullOrWhiteSpace(fields[1]));
            Assert.Contains(fields[2],
                new[] { "valid", "passed", "failed", "unknown" });
            Assert.False(string.IsNullOrWhiteSpace(fields[3]));
            Assert.False(string.IsNullOrWhiteSpace(fields[4]));
        });
        Assert.Equal(rows.Length, rows.Select(fields => fields[0]).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(rows, fields => fields[1] == "PDFA");
        Assert.Contains(rows, fields => fields[1] == "PDFUA");
        Assert.Contains(rows, fields => fields[1] == "XMP");
        Assert.Contains(rows, fields => fields[1] == "SECURITY");
        Assert.Contains(rows, fields => fields[3].StartsWith("native-", StringComparison.Ordinal));
    }

    [Fact]
    public void CorpusEvaluatorPreservesValidFailedAndUnknownResults()
    {
        var profile = ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Corpus evaluator", null, null, null),
            "hash",
            [],
            []);
        var valid = new ValidationResult(
            profile,
            [],
            true,
            0,
            JobEndStatus.Normal);
        var failed = new ValidationResult(
            profile,
            [new TestAssertion(
                0,
                new RuleId("TEST", "1", 1),
                AssertionStatus.Failed,
                null,
                null,
                "TEST",
                "failed",
                [])],
            false,
            1,
            JobEndStatus.Normal);
        var unknown = new ValidationResult(
            profile,
            [new TestAssertion(
                0,
                new RuleId("TEST", "1", 1),
                AssertionStatus.Unknown,
                "unsupported",
                null,
                "TEST",
                null,
                [])],
            false,
            1,
            JobEndStatus.Normal);

        var cases = new[]
        {
            CorpusEvaluator.Evaluate("valid", CorpusOutcome.Valid, valid),
            CorpusEvaluator.Evaluate("failed", CorpusOutcome.Failed, failed),
            CorpusEvaluator.Evaluate("unknown", CorpusOutcome.Unknown, unknown),
            CorpusEvaluator.Evaluate("malformed", CorpusOutcome.Failed,
                null, new InvalidDataException("malformed"))
        };
        var run = CorpusEvaluator.Run(cases);

        Assert.All(cases, item => Assert.True(item.Matches));
        Assert.Equal(1, run.Passed);
        Assert.Equal(2, run.Failed);
        Assert.Equal(1, run.Unknown);
    }

    [Fact]
    public void InventoryClassifiesModelFamiliesWithoutInferringParity()
    {
        var inventory = FullPortInventory.Build();
        var complete = inventory.Objects.Count(item => item.Status == CompatibilityStatus.Complete);
        var partial = inventory.Objects.Count(item => item.Status == CompatibilityStatus.Partial);
        var missing = inventory.Objects.Count(item => item.Status == CompatibilityStatus.Missing);

        Assert.True(complete > 0);
        Assert.True(partial > 0);
        Assert.True(missing > 0);
        Assert.Equal(inventory.ObjectFamilyCount, complete + partial + missing);
    }
}
