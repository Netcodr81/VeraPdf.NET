using System.Text;
using System.Text.Json;

namespace VeraPdf.Library.Processing;

public enum ProcessingReportFormat
{
    Xml,
    Json
}

public static class ProcessingReportWriter
{
    public static string WriteXml(BatchProcessingResult batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var xml = new StringBuilder();
        xml.AppendLine("<batchProcessingReport>");
        xml.AppendLine($"  <succeeded>{batch.Succeeded}</succeeded>");
        xml.AppendLine($"  <failed>{batch.Failed}</failed>");
        xml.AppendLine($"  <manualReview>{batch.ManualReview}</manualReview>");
        xml.AppendLine("  <files>");
        foreach (var result in batch.Results)
        {
            xml.AppendLine("    <file>");
            if (result.SourcePath is not null)
                xml.AppendLine($"      <source>{Escape(result.SourcePath)}</source>");
            xml.AppendLine($"      <policy>{result.Policy?.Decision.ToString() ?? "Deny"}</policy>");
            xml.AppendLine($"      <compliant>{result.Validation?.IsCompliant.ToString().ToLowerInvariant() ?? "false"}</compliant>");
            if (result.Error is not null)
                xml.AppendLine($"      <error>{Escape(result.Error)}</error>");
            xml.AppendLine("    </file>");
        }
        xml.AppendLine("  </files>");
        xml.AppendLine("</batchProcessingReport>");
        return xml.ToString();
    }

    public static string WriteJson(BatchProcessingResult batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var dto = new
        {
            succeeded = batch.Succeeded,
            failed = batch.Failed,
            manualReview = batch.ManualReview,
            files = batch.Results.Select(result => new
            {
                source = result.SourcePath,
                policy = result.Policy?.Decision.ToString(),
                compliant = result.Validation?.IsCompliant,
                error = result.Error
            })
        };
        return JsonSerializer.Serialize(dto, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    public static void Write(BatchProcessingResult batch, Stream destination, ProcessingReportFormat format)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(destination);
        var text = format switch
        {
            ProcessingReportFormat.Xml => WriteXml(batch),
            ProcessingReportFormat.Json => WriteJson(batch),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        destination.Write(Encoding.UTF8.GetBytes(text));
    }

    private static string Escape(string value) =>
        System.Security.SecurityElement.Escape(value) ?? "";
}
