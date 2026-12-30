using EDI837.Common.Models;
using EDI837.Common.Repositories;
using EDI837.Data.Sql.EfCore.Interfaces;
using EDI837.Data.Sql.EfCore.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EDI837.Data.Repositories;

internal class Edi837Repository(
    IHipaa5010DbContext dbContext
): IEdi837Repository
{
    private readonly IHipaa5010DbContext _dbContext = dbContext;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    public async Task<ParseSummary> SaveTransactionAsync(
        Edi837Transaction model,
        CancellationToken cancellationToken)
    {
        // Check for duplicate transaction
        // Skip save if match is found
        var existingTransactionId = await GetExistingTransactionIdAsync(model, cancellationToken);
        if (existingTransactionId.HasValue)
        {
            return new ParseSummary(
                TransactionId: existingTransactionId.Value,
                IsDuplicateTransaction: true,
                InsertedClaimsCount: 0,
                DuplicateClaimsCount: model.Claims.Count,
                DuplicatePatientControlNumbers: [.. model.Claims.Select(c => c.PatientControlNumber).ToList()]
            );
        }

        var existingKeySet = await GetExistingClaimKeysAsync(model.Claims, cancellationToken);
        var newClaims = new List<DbEdi837Claim>();
        var duplicatePcns = new List<string>();


        // Dedupe claims found on the transaction
        // Only include new claims
        foreach (var claimModel in model.Claims)
        {
            var key = (
                claimModel.BillingProviderNpi,
                claimModel.PatientControlNumber,
                claimModel.StatementFromDate,
                claimModel.ClaimFrequencyCode
            );

            // Also guards against duplicate claims appearing twice inside the same transmission
            if (!existingKeySet.Add(key))
            {
                duplicatePcns.Add(claimModel.PatientControlNumber);
                continue;
            }

            newClaims.Add(MapClaimToEntity(claimModel));
        }

        var transactionEntity = new DbEdi837Transaction
        {
            SenderId = model.SenderId,
            ReceiverId = model.ReceiverId,
            IsaControlNumber = model.IsaControlNumber,
            GsControlNumber = model.GsControlNumber,
            StControlNumber = model.StControlNumber,
            BhtOriginatorId = model.BhtOriginatorId,
            TransactionDate = model.TransactionDate,
            FileName = model.FileName,
            RawX12Content = model.RawX12Content,
            ProcessedAtUtc = DateTime.UtcNow,
            Claims = newClaims
        };

        _dbContext.Transactions.Add(transactionEntity);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new ParseSummary(
            TransactionId: transactionEntity.Id,
            IsDuplicateTransaction: false,
            InsertedClaimsCount: newClaims.Count,
            DuplicateClaimsCount: duplicatePcns.Count,
            DuplicatePatientControlNumbers: duplicatePcns
        );
    }

    private Task<long?> GetExistingTransactionIdAsync(
        Edi837Transaction model,
        CancellationToken cancellationToken) =>
        _dbContext.Transactions
            .AsNoTracking()
            .Where(t =>
                t.SenderId == model.SenderId &&
                t.ReceiverId == model.ReceiverId &&
                t.IsaControlNumber == model.IsaControlNumber &&
                t.StControlNumber == model.StControlNumber &&
                t.BhtOriginatorId == model.BhtOriginatorId)
            .Select(t => (long?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<HashSet<(string BillingProviderNpi, string PatientControlNumber, DateOnly StatementFromDate, string ClaimFrequencyCode)>>
        GetExistingClaimKeysAsync(
            IEnumerable<Edi837Claim> claims,
            CancellationToken cancellationToken)
    {
        var candidatePcns = claims
            .Select(c => c.PatientControlNumber)
            .Distinct()
            .ToList();

        if (candidatePcns.Count == 0)
        {
            return [];
        }

        var existingKeys = await _dbContext.Claims
            .AsNoTracking()
            .Where(c => candidatePcns.Contains(c.PatientControlNumber))
            .Select(
                c => new
                {
                    c.BillingProviderNpi,
                    c.PatientControlNumber,
                    c.StatementFromDate,
                    c.ClaimFrequencyCode
                }
            ).ToListAsync(cancellationToken);

        return [.. existingKeys
            .Select(k => (k.BillingProviderNpi, k.PatientControlNumber, k.StatementFromDate, k.ClaimFrequencyCode))
        ];
    }

    private static DbEdi837Claim MapClaimToEntity(Edi837Claim model)
        => new()
        {
            BillingProviderNpi = model.BillingProviderNpi,
            PatientControlNumber = model.PatientControlNumber,
            StatementFromDate = model.StatementFromDate,
            ClaimFrequencyCode = model.ClaimFrequencyCode,
            PayerClaimControlNum = model.PayerClaimControlNum,
            SubscriberMemberId = model.SubscriberMemberId,
            TotalClaimCharge = model.TotalClaimCharge,
            ClaimJson = JsonSerializer.Serialize(model.RawClaimPayload, JsonOptions),
            CreatedAtUtc = DateTime.UtcNow
        };
}
