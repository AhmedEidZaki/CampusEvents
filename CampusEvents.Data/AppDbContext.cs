using System.Data;
using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CampusEvents.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Event> Events => Set<Event>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<EventRegistration> Registrations => Set<EventRegistration>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        });

        b.Entity<Category>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(60).IsRequired();
            e.HasIndex(c => c.Name).IsUnique();
        });

        b.Entity<Event>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Venue).HasMaxLength(200).IsRequired();

            // RowVersion only exists on SQL Server (SQLite is used by the unit tests).
            if (Database.IsSqlServer()) e.Property(x => x.RowVersion).IsRowVersion();
            else e.Ignore(x => x.RowVersion);

            e.HasOne(x => x.Category).WithMany(c => c.Events)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Organizer).WithMany(u => u.OrganizedEvents)
                .HasForeignKey(x => x.OrganizerId).OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.Status, x.StartDate });
            e.HasIndex(x => x.CategoryId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Event_Capacity", "[Capacity] > 0");
                t.HasCheckConstraint("CK_Event_Dates", "[EndDate] > [StartDate]");
            });
        });

        b.Entity<EventRegistration>(e =>
        {
            e.HasOne(r => r.Event).WithMany(x => x.Registrations)
                .HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Student).WithMany(u => u.Registrations)
                .HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);

            // BR-02: one registration row per student per event.
            e.HasIndex(r => new { r.EventId, r.StudentId }).IsUnique();
        });
    }

    public async Task<ITransactionScope> BeginSerializableTransactionAsync(CancellationToken ct = default)
    {
        if (!Database.IsRelational()) return new NoopScope();
        var tx = await Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        return new TxScope(tx);
    }

    private sealed class NoopScope : ITransactionScope
    {
        public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TxScope : ITransactionScope
    {
        private readonly IDbContextTransaction _tx;
        public TxScope(IDbContextTransaction tx) => _tx = tx;
        public Task CommitAsync(CancellationToken ct = default) => _tx.CommitAsync(ct);
        public ValueTask DisposeAsync() => _tx.DisposeAsync();
    }
}
