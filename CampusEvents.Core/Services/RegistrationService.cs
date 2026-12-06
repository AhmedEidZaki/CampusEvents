using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusEvents.Core.Services;

public class RegistrationService : IRegistrationService
{
    private readonly IApplicationDbContext _db;
    private readonly IClock _clock;
    private readonly ILogger<RegistrationService> _logger;

    public RegistrationService(IApplicationDbContext db, IClock clock, ILogger<RegistrationService> logger)
    {
        _db = db;
        _clock = clock;
        _logger = logger;
    }

    public async Task<ServiceResult> RegisterAsync(int eventId, string studentId, CancellationToken ct = default)
    {
        try
        {
            // Serializable transaction so two students cannot take the last seat together (BR-03 / BR-07).
            await using var tx = await _db.BeginSerializableTransactionAsync(ct);

            var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId, ct);
            if (ev == null) return ServiceResult.NotFound("Event not found.");
            if (ev.Status == EventStatus.Cancelled) return ServiceResult.Fail("This event has been cancelled."); // BR-04
            if (ev.Status != EventStatus.Published) return ServiceResult.Fail("This event is not open for registration.");
            if (ev.EndDate < _clock.Now) return ServiceResult.Fail("This event has already ended."); // BR-05

            var existing = await _db.Registrations.FirstOrDefaultAsync(r => r.EventId == eventId && r.StudentId == studentId, ct);
            if (existing is { Status: RegistrationStatus.Registered })
                return ServiceResult.Fail("You are already registered for this event."); // BR-02

            var taken = await _db.Registrations.CountAsync(r => r.EventId == eventId && r.Status == RegistrationStatus.Registered, ct);
            if (taken >= ev.Capacity) return ServiceResult.Fail("This event is full."); // BR-03

            if (existing != null)
            {
                // Re-registering after a cancellation re-uses the same row (unique index on EventId + StudentId).
                existing.Status = RegistrationStatus.Registered;
                existing.RegisteredAt = _clock.Now;
                existing.CancelledAt = null;
            }
            else
            {
                _db.Registrations.Add(new EventRegistration
                {
                    EventId = eventId, StudentId = studentId,
                    Status = RegistrationStatus.Registered, RegisteredAt = _clock.Now
                });
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceResult.Ok();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.GetType().Name == "SqlException")
        {
            // Unique-index violation or deadlock victim under heavy concurrent registration.
            _logger.LogWarning(ex, "Registration failed for event {EventId}", eventId);
            return ServiceResult.Fail("We could not complete your registration. Please try again.");
        }
    }

    public async Task<ServiceResult> CancelAsync(int eventId, string studentId, CancellationToken ct = default)
    {
        var reg = await _db.Registrations.FirstOrDefaultAsync(
            r => r.EventId == eventId && r.StudentId == studentId && r.Status == RegistrationStatus.Registered, ct);
        if (reg == null) return ServiceResult.NotFound("You have no active registration for this event.");

        reg.Status = RegistrationStatus.Cancelled;
        reg.CancelledAt = _clock.Now;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public Task<bool> IsRegisteredAsync(int eventId, string studentId, CancellationToken ct = default) =>
        _db.Registrations.AnyAsync(r => r.EventId == eventId && r.StudentId == studentId && r.Status == RegistrationStatus.Registered, ct);

    public Task<List<MyRegistrationItem>> GetMyRegistrationsAsync(string studentId, CancellationToken ct = default) =>
        _db.Registrations.AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.Event!.StartDate)
            .Select(r => new MyRegistrationItem
            {
                EventId = r.EventId, EventTitle = r.Event!.Title, Venue = r.Event.Venue,
                StartDate = r.Event.StartDate, EventStatus = r.Event.Status,
                Status = r.Status, RegisteredAt = r.RegisteredAt
            })
            .ToListAsync(ct);

    public async Task<ServiceResult<List<EventRegistrationItem>>> GetForEventAsync(int eventId, Actor actor, CancellationToken ct = default)
    {
        var ev = await _db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev == null) return ServiceResult<List<EventRegistrationItem>>.NotFound("Event not found.");
        if (!actor.IsAdmin && ev.OrganizerId != actor.UserId) return ServiceResult<List<EventRegistrationItem>>.Forbidden();

        var items = await _db.Registrations.AsNoTracking()
            .Where(r => r.EventId == eventId)
            .OrderBy(r => r.RegisteredAt)
            .Select(r => new EventRegistrationItem
            {
                StudentName = r.Student!.FullName, Email = r.Student.Email ?? "",
                Status = r.Status, RegisteredAt = r.RegisteredAt, CancelledAt = r.CancelledAt
            })
            .ToListAsync(ct);
        return ServiceResult<List<EventRegistrationItem>>.Ok(items);
    }
}
