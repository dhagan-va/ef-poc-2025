using EDI837.Data.Sql.EfCore.Interfaces;
using EDI837.Data.Sql.EfCore.Models;
using Microsoft.EntityFrameworkCore;

namespace EDI837.Data.Sql.EfCore.DbContexts;

internal class Hipaa5010DbContext(DbContextOptions<Hipaa5010DbContext> options) : DbContext(options), IHipaa5010DbContext
{
    public DbSet<DbEdi837Transaction> Transactions => Set<DbEdi837Transaction>();
    public DbSet<DbEdi837Claim> Claims => Set<DbEdi837Claim>();

    #region Migration Definition
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DbEdi837Transaction>(entity =>
        {
            entity.ToTable("Edi837Transaction");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RawX12Content).HasColumnType("nvarchar(max)");

            entity.HasIndex(e => new
            {
                e.SenderId,
                e.ReceiverId,
                e.IsaControlNumber,
                e.StControlNumber,
                e.BhtOriginatorId
            })
            .IsUnique()
            .HasDatabaseName("UQ_Edi837Transaction_Dedupe");

            entity.HasMany(e => e.Claims)
                  .WithOne(c => c.Transaction)
                  .HasForeignKey(c => c.TransactionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DbEdi837Claim>(entity =>
        {
            entity.ToTable("Edi837Claim");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TotalClaimCharge).HasPrecision(12, 2);
            entity.Property(e => e.ClaimFrequencyCode).IsFixedLength().HasMaxLength(1);

            entity.Property(e => e.ClaimJson).HasColumnType("nvarchar(max)");

            entity.HasIndex(e => new
            {
                e.BillingProviderNpi,
                e.PatientControlNumber,
                e.StatementFromDate,
                e.ClaimFrequencyCode
            })
            .IsUnique()
            .HasDatabaseName("UQ_Edi837Claims_Dedupe");

            entity.HasIndex(e => e.PayerClaimControlNum)
                  .HasFilter("[PayerClaimControlNum] IS NOT NULL");
        });
    }
    #endregion
}