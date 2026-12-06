using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Core.Services;

public class EventService : IEventService
{
    private readonly IApplicationDbContext _db;
    private readonly IClock _clock;

    public EventService(IApplicationDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    private static bool CanModify(Event ev, Actor actor) => actor.IsAdmin || ev.OrganizerId == actor.UserId; // BR-06

    // ---------- Queries ----------

    public async Task<PagedResult<EventListItem>> SearchAsync(EventFilter f, CancellationToken ct = default)
    {
        var now = _clock.Now;
        var q = _db.Events.AsNoTracking().Where(e => e.Status == EventStatus.Published);

        if (!f.IncludePast) q = q.Where(e => e.EndDate >= now);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(e => e.Title.Contains(s) || e.Description.Contains(s) || e.Venue.Contains(s));
        }
        if (f.CategoryId.HasValue) q = q.Where(e => e.CategoryId == f.CategoryId.Value);
        if (f.From.HasValue) { var from = f.From.Value.Date; q = q.Where(e => e.EndDate >= from); }
        if (f.To.HasValue) { var to = f.To.Value.Date.AddDays(1); q = q.Where(e => e.StartDate < to); }
        if (f.AvailableOnly)
            q = q.Where(e => e.Capacity > e.Registrations.Count(r => r.Status == RegistrationStatus.Registered));

        var page = Math.Max(1, f.Page);
        var size = Math.Clamp(f.PageSize, 1, 50);
        var total = await q.CountAsync(ct);
        var items = await Project(q.OrderBy(e => e.StartDate).Skip((page - 1) * size).Take(size)).ToListAsync(ct);

        return new PagedResult<EventListItem> { Items = items, Total = total, Page = page, PageSize = size };
    }

    public async Task<ServiceResult<EventDetails>> GetDetailsAsync(int id, Actor? viewer, CancellationToken ct = default)
    {
        var ev = await _db.Events.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EventDetails
            {
                Id = e.Id, Title = e.Title, Description = e.Description, Venue = e.Venue,
                StartDate = e.StartDate, EndDate = e.EndDate, Capacity = e.Capacity, Status = e.Status,
                CategoryId = e.CategoryId, CategoryName = e.Category!.Name,
                OrganizerId = e.OrganizerId, OrganizerName = e.Organizer!.FullName,
                RemainingSeats = e.Capacity - e.Registrations.Count(r => r.Status == RegistrationStatus.Registered)
            })
            .FirstOrDefaultAsync(ct);

        if (ev == null) return ServiceResult<EventDetails>.NotFound("Event not found.");

        // Draft / Pending events are visible only to the owner and admins.
        var isPublic = ev.Status == EventStatus.Published || ev.Status == EventStatus.Cancelled;
        var isOwnerOrAdmin = viewer != null && (viewer.IsAdmin || viewer.UserId == ev.OrganizerId);
        if (!isPublic && !isOwnerOrAdmin) return ServiceResult<EventDetails>.NotFound("Event not found.");

        ev.IsEnded = ev.EndDate < _clock.Now;
        return ServiceResult<EventDetails>.Ok(ev);
    }

    public Task<List<EventListItem>> GetOrganizerEventsAsync(string organizerId, CancellationToken ct = default) =>
        Project(_db.Events.AsNoTracking().Where(e => e.OrganizerId == organizerId).OrderByDescending(e => e.StartDate)).ToListAsync(ct);

    public Task<List<EventListItem>> GetAllAsync(EventStatus? status, CancellationToken ct = default)
    {
        var q = _db.Events.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(e => e.Status == status.Value);
        return Project(q.OrderByDescending(e => e.StartDate)).ToListAsync(ct);
    }

    private static IQueryable<EventListItem> Project(IQueryable<Event> q) =>
        q.Select(e => new EventListItem
        {
            Id = e.Id, Title = e.Title, Venue = e.Venue, StartDate = e.StartDate, EndDate = e.EndDate,
            CategoryName = e.Category!.Name, OrganizerName = e.Organizer!.FullName,
            Capacity = e.Capacity, Status = e.Status,
            RemainingSeats = e.Capacity - e.Registrations.Count(r => r.Status == RegistrationStatus.Registered)
        });

    // ---------- Commands ----------

    public async Task<ServiceResult<int>> CreateAsync(EventInput input, string organizerId, CancellationToken ct = default)
    {
        var invalid = await ValidateAsync(input, ct);
        if (invalid != null) return ServiceResult<int>.Fail(invalid);

        var ev = new Event
        {
            Title = input.Title.Trim(), Description = input.Description.Trim(), Venue = input.Venue.Trim(),
            StartDate = input.StartDate, EndDate = input.EndDate, Capacity = input.Capacity,
            CategoryId = input.CategoryId, OrganizerId = organizerId,
            Status = EventStatus.Draft, CreatedAt = DateTime.UtcNow
        };
        _db.Events.Add(ev);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<int>.Ok(ev.Id);
    }

    public async Task<ServiceResult> UpdateAsync(int id, EventInput input, Actor actor, CancellationToken ct = default)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev == null) return ServiceResult.NotFound("Event not found.");
        if (!CanModify(ev, actor)) return ServiceResult.Forbidden();
        if (ev.Status == EventStatus.Cancelled) return ServiceResult.Fail("Cancelled events cannot be edited.");

        var invalid = await ValidateAsync(input, ct);
        if (invalid != null) return ServiceResult.Fail(invalid);

        var registered = await _db.Registrations.CountAsync(r => r.EventId == id && r.Status == RegistrationStatus.Registered, ct);
        if (input.Capacity < registered)
            return ServiceResult.Fail($"Capacity cannot be lower than the {registered} current registrations."); // BR-07

        ev.Title = input.Title.Trim(); ev.Description = input.Description.Trim(); ev.Venue = input.Venue.Trim();
        ev.StartDate = input.StartDate; ev.EndDate = input.EndDate;
        ev.Capacity = input.Capacity; ev.CategoryId = input.CategoryId;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> SubmitForPublishAsync(int id, Actor actor, CancellationToken ct = default)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev == null) return ServiceResult.NotFound("Event not found.");
        if (!CanModify(ev, actor)) return ServiceResult.Forbidden();
        if (ev.Status != EventStatus.Draft) return ServiceResult.Fail("Only draft events can be submitted for publishing.");

        ev.Status = EventStatus.Pending;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> CancelAsync(int id, Actor actor, CancellationToken ct = default)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev == null) return ServiceResult.NotFound("Event not found.");
        if (!CanModify(ev, actor)) return ServiceResult.Forbidden();
        if (ev.Status == EventStatus.Cancelled) return ServiceResult.Fail("The event is already cancelled.");

        // OD-06: registrations stay as they are; no notifications in the MVP.
        ev.Status = EventStatus.Cancelled;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ApproveAsync(int id, Actor actor, CancellationToken ct = default)
    {
        if (!actor.IsAdmin) return ServiceResult.Forbidden("Only administrators can approve events.");
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev == null) return ServiceResult.NotFound("Event not found.");
        if (ev.Status != EventStatus.Pending) return ServiceResult.Fail("Only pending events can be approved.");

        ev.Status = EventStatus.Published;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> RejectAsync(int id, Actor actor, CancellationToken ct = default)
    {
        if (!actor.IsAdmin) return ServiceResult.Forbidden("Only administrators can reject events.");
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ev == null) return ServiceResult.NotFound("Event not found.");
        if (ev.Status != EventStatus.Pending) return ServiceResult.Fail("Only pending events can be rejected.");

        ev.Status = EventStatus.Draft;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    // BR-01 + basic sanity rules (server-side, BR-08)
    private async Task<string?> ValidateAsync(EventInput i, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(i.Title)) return "Title is required.";
        if (string.IsNullOrWhiteSpace(i.Description)) return "Description is required.";
        if (string.IsNullOrWhiteSpace(i.Venue)) return "Venue is required.";
        if (i.EndDate <= i.StartDate) return "End date must be after the start date.";
        if (i.Capacity <= 0) return "Capacity must be greater than zero.";
        if (!await _db.Categories.AnyAsync(c => c.Id == i.CategoryId, ct)) return "Please choose a valid category.";
        return null;
    }
}
