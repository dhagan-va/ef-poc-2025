using EdiConsole.Domain.Tracking;
using EdiConsole.Ingestion;
using EdiConsole.Validation;
using EdiConsole.Validation.Envelope;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Tests.Support;

/// <summary>
/// The validators as the app registers them, for tests that check who reports what: <c>IsValid</c> or a rule.
/// </summary>
internal static class AppValidation
{
    /// <summary>The transaction validator from the app's container: <c>IsValid</c>, then every rule.</summary>
    /// <param name="settings">Changes to the "Ingestion" settings, which start at their defaults.</param>
    public static ITransactionValidator TransactionValidator(Action<IngestionOptions>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure(settings ?? (_ => { }));
        services.AddValidation();
        return services.BuildServiceProvider().GetRequiredService<ITransactionValidator>();
    }

    /// <summary>The envelope validator from the app's container: <c>Validate()</c> on each segment, then every rule.</summary>
    /// <param name="partner">The partner profile, which starts empty.</param>
    public static IEnvelopeValidator EnvelopeValidator(Action<PartnerOptions>? partner = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure(partner ?? (_ => { }));
        services.AddValidation();
        return services.BuildServiceProvider().GetRequiredService<IEnvelopeValidator>();
    }

    /// <summary>
    /// The rows about one segment and one of its elements, as "location code": "SV1 RequiredSegmentMissing" for the
    /// segment, or "SV107-2 InvalidDiagnosisPointer" for the element, whose location starts the message, ours and
    /// <c>IsValid</c>'s alike.
    /// </summary>
    /// <param name="issues">What the validator returned.</param>
    /// <param name="segment">The segment's ID, e.g. SV1.</param>
    /// <param name="position">Its position, which tells it from the other claims' or lines'.</param>
    /// <param name="element">The element, e.g. 7 for SV107; rows about the segment's other elements are left out.
    /// </param>
    public static string[] About(IEnumerable<ValidationIssue> issues, string segment, int position, int element) =>
    [
        .. issues
            .Where(issue => issue.Segment == segment && issue.SegmentPosition == position
                && (issue.ElementPosition is null || issue.ElementPosition == element))
            .Select(issue => issue.ElementPosition is null
                ? $"{segment} {issue.Code}"
                : $"{issue.Message[..issue.Message.IndexOfAny([' ', ':'])]} {issue.Code}"),
    ];
}
