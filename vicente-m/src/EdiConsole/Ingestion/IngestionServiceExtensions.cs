using EdiConsole.Mapping;
using EdiConsole.Parsing;
using EdiConsole.Persistence;
using EdiConsole.Sourcing;
using EdiConsole.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EdiConsole.Ingestion;

public static class IngestionServiceExtensions
{
    /// <summary>
    /// Registers the ingestion workflow: the facade and its options, plus everything the facade runs
    /// (the file source, the parser, the validators and their rules, the mapper and the database).
    /// </summary>
    public static IServiceCollection AddIngestion(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<IngestionOptions>()
            .BindConfiguration(IngestionOptions.SectionName)
            .Validate(
                options => options.SnipLevel is >= 1 and <= 7,
                "Ingestion:SnipLevel must be 1–7 (the SNIP levels).");

        // Its check is in AddValidation; it runs when the host starts, so a bad profile stops the run before any file.
        services.AddOptions<PartnerOptions>().BindConfiguration(PartnerOptions.SectionName).ValidateOnStart();

        // Stateless: one instance for the whole run.
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IEdiParser, EdiFabricParser>();
        services.AddSingleton<IClaimMapper, ClaimMapper>();

        services.AddValidation();
        services.AddFileSource();
        services.AddEdiPersistence(configuration);

        // Scoped: one per file (see the loop in FolderIngestion). The facade's DbContext tracks what it saves,
        // so it must not outlive a file.
        services.AddScoped<IIngestionService, IngestionService>();

        // Stateless: a run keeps its state in locals, so one instance is enough.
        services.AddSingleton<FolderIngestion>();

        return services;
    }
}
