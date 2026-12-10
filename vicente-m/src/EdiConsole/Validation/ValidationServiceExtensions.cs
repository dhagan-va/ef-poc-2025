using EdiConsole.Validation.Envelope;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Validation;

public static class ValidationServiceExtensions
{
    /// <summary>
    /// Registers the validators and our rules. A rule's type argument decides where it runs: an
    /// <c>IValidationRule&lt;GroupScope&gt;</c> runs once per group. All are stateless: one instance for the whole run.
    /// </summary>
    public static IServiceCollection AddValidation(this IServiceCollection services)
    {
        // The envelope, judged before any transaction set.
        services.AddSingleton<IEnvelopeValidator, EnvelopeValidator>();
        services.AddSingleton<IValidationRule<InterchangeScope>, InterchangeTrailerRule>();          // once per interchange
        services.AddSingleton<IValidationRule<GroupScope>, GroupTrailerRule>();                      // once per group
        services.AddSingleton<IValidationRule<GroupScope>, UniqueTransactionControlNumberRule>();    // once per group
        services.AddSingleton<IValidationRule<GroupScope>, ImplementationReferenceRule>();           // once per group

        // Each transaction set.
        services.AddSingleton<ITransactionValidator, EdiFabricValidator>();

        return services;
    }
}
