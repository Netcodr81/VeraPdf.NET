using System.Text;
using VeraPdf.Library.Features;
using VeraPdf.Library.Profiles;
using VeraPdf.Library.Results;
using VeraPdf.Library.Validation;
using VeraPdf.Parser.Pd;

namespace VeraPdf.Library.Processing;

public sealed record ProcessingOptions(
    ValidatorConfiguration? ValidatorConfiguration = null,
    bool ExtractFeatures = true,
    bool RecordPassedAssertions = true,
    PolicyMode PolicyMode = PolicyMode.CompliantOnly,
    IReadOnlyList<IProcessingPlugin>? Plugins = null);

public interface IProcessingPlugin
{
    ProcessingResult AfterProcessing(ProcessingResult result);
}

public sealed record ProcessingResult(
    string? SourcePath,
    ValidationResult? Validation,
    PdfFeatureReport? Features,
    PolicyResult? Policy,
    string? Error);

public sealed record BatchProcessingResult(
    IReadOnlyList<ProcessingResult> Results,
    int Succeeded,
    int Failed,
    int ManualReview);

public static class VeraPdfProcessor
{
    public static ProcessingResult ProcessFile(
        FileInfo input,
        ValidationProfile profile,
        ProcessingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(profile);
        options ??= new ProcessingOptions();

        if (!input.Exists)
            return new ProcessingResult(input.FullName, null, null, null, "The input PDF file does not exist.");

        try
        {
            using var file = input.OpenRead();
            using var copy = new MemoryStream();
            file.CopyTo(copy);
            var bytes = copy.ToArray();
            using var document = PdfDocument.Open(new MemoryStream(bytes), leaveOpen: false);
            var configuration = options.ValidatorConfiguration ??
                                new ValidatorConfiguration { RecordPasses = options.RecordPassedAssertions };
            var validation = VeraPdfValidator.Validate(document, bytes, profile, configuration);
            var features = options.ExtractFeatures ? PdfFeatureReport.Extract(document) : null;
            var policy = ValidationPolicy.Evaluate(validation, options.PolicyMode);
            var result = new ProcessingResult(input.FullName, validation, features, policy, null);
            return ApplyPlugins(result, options);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                          FormatException or InvalidDataException or InvalidOperationException)
        {
            var result = new ProcessingResult(input.FullName, null, null, null, exception.Message);
            return ApplyPlugins(result, options);
        }
    }

    public static BatchProcessingResult ProcessFiles(
        IEnumerable<FileInfo> inputs,
        ValidationProfile profile,
        ProcessingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(profile);
        options ??= new ProcessingOptions();

        var results = new List<ProcessingResult>();
        foreach (var input in inputs)
        {
            ArgumentNullException.ThrowIfNull(input);
            results.Add(ProcessFile(input, profile, options));
        }
        return Summarize(results);
    }

    public static BatchProcessingResult ProcessDirectory(
        DirectoryInfo directory,
        string searchPattern,
        ValidationProfile profile,
        ProcessingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentException.ThrowIfNullOrEmpty(searchPattern);
        ArgumentNullException.ThrowIfNull(profile);
        if (!directory.Exists)
            return Summarize([new ProcessingResult(directory.FullName, null, null, null,
                "The input directory does not exist.")]);
        return ProcessFiles(directory.EnumerateFiles(searchPattern, SearchOption.AllDirectories)
            .OrderBy(file => file.FullName, StringComparer.Ordinal),
            profile, options);
    }

    private static ProcessingResult ApplyPlugins(ProcessingResult result, ProcessingOptions options)
    {
        if (options.Plugins is null)
            return result;
        foreach (var plugin in options.Plugins)
        {
            ArgumentNullException.ThrowIfNull(plugin);
            result = plugin.AfterProcessing(result);
            ArgumentNullException.ThrowIfNull(result);
        }
        return result;
    }

    private static BatchProcessingResult Summarize(IReadOnlyList<ProcessingResult> results)
    {
        var failed = results.Count(result => result.Error is not null ||
                                             result.Policy?.Decision == PolicyDecision.Deny);
        var review = results.Count(result => result.Policy?.Decision == PolicyDecision.ManualReview);
        var succeeded = results.Count - failed - review;
        return new BatchProcessingResult(
            Array.AsReadOnly(results.ToArray()),
            succeeded,
            failed,
            review);
    }
}
