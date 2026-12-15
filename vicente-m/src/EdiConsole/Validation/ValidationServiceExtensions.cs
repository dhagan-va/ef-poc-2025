using EdiConsole.Validation.CodeSets;
using EdiConsole.Validation.Envelope;
using EdiConsole.Validation.Transactions;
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

        // Each transaction set: EdiFabric's IsValid, then our rules in one walk. A rule registered as
        // IValidationRule<ClaimScope> runs once per claim, one as IValidationRule<ServiceLineScope> once per line.
        services.AddSingleton<ITransactionValidator, TransactionValidator>();
        services.AddSingleton<EdiFabricValidator>();
        services.AddSingleton<TransactionWalk>();
        services.AddSingleton<IValidationRule<SubscriberScope>, SubscriberPatientIsPersonRule>();      // once per subscriber
        services.AddSingleton<IValidationRule<SubscriberScope>, SubscriberPatientDemographicsRule>();  // once per subscriber
        services.AddSingleton<IValidationRule<SubscriberScope>, SubscriberIdRequiredRule>();           // once per subscriber
        services.AddSingleton<IValidationRule<ServiceLineScope>, DiagnosisPointerRule>();             // once per service line

        // SNIP 5: the code lists, read once, and the rules that check codes against them. The place-of-service rule
        // checks a code at two levels, so it's registered for each, on one instance: it runs once per claim and once
        // per service line.
        services.AddSingleton<ICodeSets>(_ =>
            new FileCodeSets(Path.Combine(AppContext.BaseDirectory, FileCodeSets.FolderName)));
        services.AddSingleton<PlaceOfServiceRule>();
        services.AddSingleton<IValidationRule<ClaimScope>>(sp => sp.GetRequiredService<PlaceOfServiceRule>());
        services.AddSingleton<IValidationRule<ServiceLineScope>>(sp => sp.GetRequiredService<PlaceOfServiceRule>());
        services.AddSingleton<IValidationRule<ClaimScope>, DiagnosisCodeRule>();               // once per claim
        services.AddSingleton<IValidationRule<ServiceLineScope>, ProcedureCodeRule>();         // once per service line

        return services;
    }
}
