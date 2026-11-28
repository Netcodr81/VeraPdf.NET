using System.Text;
using VeraPdf.Library.Profiles;
using VeraPdf.Library.Processing;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;

namespace VeraPdf.Library.Tests;

public class Phase7ProcessingTests
{
    [Fact]
    public void ProcessesSingleFileWithPolicyFeatureAndReport()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");
        File.WriteAllText(path, CreatePdf(), Encoding.ASCII);
        try
        {
            var profile = CreateProfile("headerOffset == 0");
            var result = VeraPdfProcessor.ProcessFile(
                new FileInfo(path),
                profile,
                new ProcessingOptions(ExtractFeatures: true, RecordPassedAssertions: true));

            Assert.Null(result.Error);
            Assert.True(result.Validation!.IsCompliant);
            Assert.Equal(PolicyDecision.Allow, result.Policy!.Decision);
            Assert.NotNull(result.Features);
            Assert.Equal(1, result.Features!.PageCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BatchProcessingAndPluginRecordSuccessFailureAndReview()
    {
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
        try
        {
            var good = Path.Combine(directory.FullName, "good.pdf");
            var bad = Path.Combine(directory.FullName, "bad.txt");
            File.WriteAllText(good, CreatePdf(), Encoding.ASCII);
            File.WriteAllText(bad, "not pdf", Encoding.ASCII);
            var plugin = new AddPluginErrorPlugin();
            var options = new ProcessingOptions(
                ExtractFeatures: true,
                RecordPassedAssertions: false,
                PolicyMode: PolicyMode.CompliantOnly,
                Plugins: [plugin]);

            var batch = VeraPdfProcessor.ProcessFiles(
                [new FileInfo(good), new FileInfo(bad)],
                CreateProfile("headerOffset == 0"),
                options);

            Assert.Equal(1, batch.Succeeded);
            Assert.Equal(1, batch.Failed);

            var xml = ProcessingReportWriter.WriteXml(batch);
            Assert.Contains("<batchProcessingReport>", xml, StringComparison.Ordinal);
            Assert.Contains("<succeeded>1</succeeded>", xml, StringComparison.Ordinal);
            using var jsonStream = new MemoryStream();
            ProcessingReportWriter.Write(batch, jsonStream, ProcessingReportFormat.Json);
            jsonStream.Position = 0;
            using var reader = new StreamReader(jsonStream);
            Assert.Contains("\"manualReview\"", reader.ReadToEnd(), StringComparison.Ordinal);
            Assert.True(plugin.CallCount >= 2);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void MissingFileAndMissingDirectoryReturnExplicitFailures()
    {
        var missingFile = VeraPdfProcessor.ProcessFile(
            new FileInfo(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf")),
            CreateProfile("true"));
        Assert.NotNull(missingFile.Error);
        Assert.Null(missingFile.Validation);

        var missingDirectory = VeraPdfProcessor.ProcessDirectory(
            new DirectoryInfo(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())),
            "*.pdf",
            CreateProfile("true"));
        Assert.Single(missingDirectory.Results);
        Assert.NotNull(missingDirectory.Results[0].Error);
        Assert.Equal(1, missingDirectory.Failed);
    }

    [Fact]
    public void PolicyDistinguishesAllowDenyAndReview()
    {
        var profileAllow = CreateProfile("headerOffset == 0");
        using var pdf = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var allow = VeraPdfValidator.Validate(pdf, profileAllow);
        Assert.Equal(PolicyDecision.Allow, ValidationPolicy.Evaluate(allow).Decision);

        var profileFail = CreateProfile("nrIndirects == 999");
        using var pdfFail = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var fail = VeraPdfValidator.Validate(pdfFail, profileFail);
        Assert.Equal(PolicyDecision.Deny, ValidationPolicy.Evaluate(fail).Decision);

        var profileUnknown = CreateProfile("UnsupportedObject", "unknownProperty == true");
        using var pdfUnknown = new MemoryStream(Encoding.ASCII.GetBytes(CreatePdf()));
        var unknown = VeraPdfValidator.Validate(pdfUnknown, profileUnknown);
        Assert.Equal(PolicyDecision.ManualReview, ValidationPolicy.Evaluate(unknown).Decision);
    }

    [Fact]
    public void ProcessingArgumentsRejectNulls()
    {
        Assert.Throws<ArgumentNullException>(() =>
            VeraPdfProcessor.ProcessFile(null!, CreateProfile("true")));
        Assert.Throws<ArgumentNullException>(() =>
            VeraPdfProcessor.ProcessFiles(null!, CreateProfile("true")));
        Assert.Throws<ArgumentNullException>(() =>
            VeraPdfProcessor.ProcessDirectory(null!, "*.pdf", CreateProfile("true")));
        Assert.Throws<ArgumentNullException>(() =>
            ProcessingReportWriter.WriteXml(null!));
        Assert.Throws<ArgumentNullException>(() =>
            ProcessingReportWriter.WriteJson(null!));
    }

    private sealed class AddPluginErrorPlugin : IProcessingPlugin
    {
        public int CallCount { get; private set; }
        public ProcessingResult AfterProcessing(ProcessingResult result)
        {
            CallCount++;
            return result;
        }
    }

    private static ValidationProfile CreateProfile(string test) =>
        CreateProfile("CosDocument", test);

    private static ValidationProfile CreateProfile(string objectName, string test) =>
        ValidationProfile.Create(
            "TEST",
            new ProfileDetails("Phase 7 test", null, null, null),
            "hash",
            [
                new Rule(
                    new RuleId("TEST", "phase7", 1),
                    objectName,
                    null,
                    null,
                    "phase7",
                    test,
                    new ErrorDetails("failed", []),
                    [])
            ],
            []);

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
