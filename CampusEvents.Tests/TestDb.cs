using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using CampusEvents.Core.Services;
using CampusEvents.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusEvents.Tests;

/// <summary>A clock the tests control, so "ended event" / "upcoming event" are deterministic.</summary>
public class FakeClock : IClock
{
    public FakeClock(DateTime now) => Now = now;
    public DateTime Now { get; set; }
}

/// <summary>
/// One fresh in-memory SQLite database per test (real relational engine: foreign keys,
/// the unique index on Registrations and the CHECK constraints on Events are all enforced).
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public AppDbContext Db { get; }
    public FakeClock Clock { get; } = new(new DateTime(2026, 12, 6, 12, 0, 0));

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        Db = new AppDbContext(options);
        Db.Database.EnsureCreated();
    }

    // ---- services under test ----
    public EventService Events => new(Db, Clock);
    public RegistrationService Registrations => new(Db, Clock, NullLogger<RegistrationService>.Instance);

    // ---- seed helpers ----
    public ApplicationUser AddUser(string id, string? fullName = null)
    {
        var email = $"{id}@test.local";
        var user = new ApplicationUser
        {
            Id = id, UserName = email, NormalizedUserName = email.ToUpperInvariant(),
            Email = email, NormalizedEmail = email.ToUpperInvariant(), FullName = fullName ?? id
        };
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    public Category AddCategory(string name = "Workshop")
    {
        var c = new Category { Name = name };
        Db.Categories.Add(c);
        Db.SaveChanges();
        return c;
    }

    public Event AddEvent(string organizerId, int categoryId, EventStatus status = EventStatus.Published,
        int capacity = 10, DateTime? start = null, DateTime? end = null, string title = "Sample Event",
        string description = "Sample description", string venue = "Hall A")
    {
        var s = start ?? Clock.Now.AddDays(7);
        var ev = new Event
        {
            Title = title, Description = description, Venue = venue,
            StartDate = s, EndDate = end ?? s.AddHours(2),
            Capacity = capacity, Status = status,
            CategoryId = categoryId, OrganizerId = organizerId, CreatedAt = Clock.Now
        };
        Db.Events.Add(ev);
        Db.SaveChanges();
        return ev;
    }

    public EventRegistration AddRegistration(int eventId, string studentId,
        RegistrationStatus status = RegistrationStatus.Registered)
    {
        var r = new EventRegistration
        {
            EventId = eventId, StudentId = studentId, Status = status, RegisteredAt = Clock.Now,
            CancelledAt = status == RegistrationStatus.Cancelled ? Clock.Now : null
        };
        Db.Registrations.Add(r);
        Db.SaveChanges();
        return r;
    }

    public EventInput ValidInput(int categoryId) => new()
    {
        Title = "Hackathon", Description = "A 24h coding event", Venue = "Main Hall",
        StartDate = Clock.Now.AddDays(7), EndDate = Clock.Now.AddDays(7).AddHours(2),
        Capacity = 30, CategoryId = categoryId
    };

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
