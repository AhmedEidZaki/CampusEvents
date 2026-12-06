using CampusEvents.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Core.Abstractions;

public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}

public interface IApplicationDbContext
{
    DbSet<Event> Events { get; }
    DbSet<Category> Categories { get; }
    DbSet<EventRegistration> Registrations { get; }
    DbSet<ApplicationUser> Users { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    /// <summary>Serializable transaction on relational providers; no-op otherwise.</summary>
    Task<ITransactionScope> BeginSerializableTransactionAsync(CancellationToken ct = default);
}

public interface IClock
{
    DateTime Now { get; }
}

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}
