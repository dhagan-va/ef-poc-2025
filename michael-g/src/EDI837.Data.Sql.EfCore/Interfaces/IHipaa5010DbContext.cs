using EDI837.Data.Sql.EfCore.Models;
using Microsoft.EntityFrameworkCore;

namespace EDI837.Data.Sql.EfCore.Interfaces;

public interface IHipaa5010DbContext
{
    DbSet<DbEdi837Transaction> Transactions { get; }
    DbSet<DbEdi837Claim> Claims { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}