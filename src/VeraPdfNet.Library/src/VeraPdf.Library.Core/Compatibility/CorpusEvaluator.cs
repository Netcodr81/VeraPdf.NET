using VeraPdf.Library.Results;

namespace VeraPdf.Library.Compatibility;

public enum CorpusOutcome
{
    Valid,
    Passed,
    Failed,
    Unknown
}

public sealed record CorpusCaseResult(
    string Id,
    CorpusOutcome Expected,
    CorpusOutcome Actual,
    bool Matches);

public sealed record CorpusRunResult(
    IReadOnlyList<CorpusCaseResult> Cases,
    int Passed,
    int Failed,
    int Unknown);

public static class CorpusEvaluator
{
    public static CorpusCaseResult Evaluate(
        string id,
        CorpusOutcome expected,
        ValidationResult? validation,
        Exception? processingError = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        var actual = processingError is not null
            ? CorpusOutcome.Failed
            : validation is null
                ? CorpusOutcome.Failed
                : validation.IsCompliant
                    ? CorpusOutcome.Valid
                    : validation.Assertions.Any(assertion =>
                        assertion.Status == AssertionStatus.Unknown)
                        ? CorpusOutcome.Unknown
                        : CorpusOutcome.Failed;
        return new CorpusCaseResult(id, expected, actual, expected == actual);
    }

    public static CorpusRunResult Run(
        IEnumerable<CorpusCaseResult> cases)
    {
        ArgumentNullException.ThrowIfNull(cases);
        var list = cases.ToArray();
        return new CorpusRunResult(
            Array.AsReadOnly(list),
            list.Count(item => item.Matches &&
                              item.Actual is CorpusOutcome.Valid or CorpusOutcome.Passed),
            list.Count(item => !item.Matches || item.Actual == CorpusOutcome.Failed),
            list.Count(item => item.Actual == CorpusOutcome.Unknown));
    }
}
