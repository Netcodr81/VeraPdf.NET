using VeraPdf.Library.Results;

namespace VeraPdf.Library.Processing;

public enum PolicyDecision
{
    Allow,
    Deny,
    ManualReview
}

public enum PolicyMode
{
    CompliantOnly,
    NoFailures,
    AllChecksRecorded
}

public sealed record PolicyResult(PolicyDecision Decision, string Reason);

public static class ValidationPolicy
{
    public static PolicyResult Evaluate(ValidationResult result, PolicyMode mode = PolicyMode.CompliantOnly)
    {
        ArgumentNullException.ThrowIfNull(result);
        var unknown = result.Assertions.Any(assertion => assertion.Status == AssertionStatus.Unknown);
        var failed = result.Assertions.Any(assertion => assertion.Status == AssertionStatus.Failed) ||
                     result.FailedChecks is { Count: > 0 };
        return mode switch
        {
            PolicyMode.CompliantOnly when unknown => new PolicyResult(
                PolicyDecision.ManualReview,
                "One or more checks could not be evaluated."),
            PolicyMode.CompliantOnly when failed => new PolicyResult(
                PolicyDecision.Deny,
                "One or more validation checks failed."),
            PolicyMode.CompliantOnly when result.IsCompliant => new PolicyResult(
                PolicyDecision.Allow,
                "The validation result is compliant."),
            PolicyMode.NoFailures when unknown => new PolicyResult(
                PolicyDecision.ManualReview,
                "One or more checks could not be evaluated."),
            PolicyMode.NoFailures when failed => new PolicyResult(
                PolicyDecision.Deny,
                "One or more validation checks failed."),
            PolicyMode.NoFailures => new PolicyResult(
                PolicyDecision.Allow,
                "No validation failures were recorded."),
            PolicyMode.AllChecksRecorded when unknown => new PolicyResult(
                PolicyDecision.ManualReview,
                "Unknown assertions require manual review."),
            PolicyMode.AllChecksRecorded when result.TotalAssertions > 0 &&
                                           result.Assertions.Count == 0 => new PolicyResult(
                PolicyDecision.ManualReview,
                "Passed assertions were not recorded."),
            PolicyMode.AllChecksRecorded when failed => new PolicyResult(
                PolicyDecision.Deny,
                "One or more validation checks failed."),
            PolicyMode.AllChecksRecorded => new PolicyResult(
                PolicyDecision.Allow,
                "All checks were recorded without failure."),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }
}
