using EdiConsole.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Tests.Support;

/// <summary>
/// The validators as the app registers them, for tests that check who reports what: <c>IsValid</c> or a rule.
/// </summary>
internal static class AppValidation
{
    /// <summary>The transaction validator from the app's container: <c>IsValid</c>, then every rule.</summary>
    public static ITransactionValidator TransactionValidator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddValidation();
        return services.BuildServiceProvider().GetRequiredService<ITransactionValidator>();
    }
}
