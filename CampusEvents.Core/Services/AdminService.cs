using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Core.Services;

public class AdminService : IAdminService
{
    private readonly IApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IClock _clock;

    public AdminService(IApplicationDbContext db, UserManager<ApplicationUser> users, IClock clock)
    {
        _db = db;
        _users = users;
        _clock = clock;
    }

    public async Task<DashboardStats> GetStatsAsync(CancellationToken ct = default)
    {
        var now = _clock.Now;
        return new DashboardStats
        {
            TotalUsers = await _db.Users.CountAsync(ct),
            TotalEvents = await _db.Events.CountAsync(ct),
            PublishedEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Published, ct),
            PendingEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Pending, ct),
            CancelledEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Cancelled, ct),
            UpcomingEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Published && e.StartDate >= now, ct),
            ActiveRegistrations = await _db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Registered, ct)
        };
    }

    public async Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default)
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync(ct);
        var list = new List<UserListItem>();
        foreach (var u in users)
        {
            var roles = await _users.GetRolesAsync(u);
            list.Add(new UserListItem
            {
                Id = u.Id, FullName = u.FullName, Email = u.Email ?? "",
                Role = roles.FirstOrDefault() ?? "-", IsActive = u.IsActive
            });
        }
        return list;
    }

    public async Task<ServiceResult> SetActiveAsync(string targetUserId, bool active, string currentUserId)
    {
        if (targetUserId == currentUserId) return ServiceResult.Fail("You cannot change your own status.");
        var user = await _users.FindByIdAsync(targetUserId);
        if (user == null) return ServiceResult.NotFound("User not found.");

        user.IsActive = active;
        var res = await _users.UpdateAsync(user);
        if (!res.Succeeded) return ServiceResult.Fail(string.Join(" ", res.Errors.Select(e => e.Description)));
        await _users.UpdateSecurityStampAsync(user); // signs out existing sessions of a deactivated user
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ChangeRoleAsync(string targetUserId, string newRole, string currentUserId)
    {
        if (!Roles.All.Contains(newRole)) return ServiceResult.Fail("Unknown role.");
        if (targetUserId == currentUserId) return ServiceResult.Fail("You cannot change your own role.");
        var user = await _users.FindByIdAsync(targetUserId);
        if (user == null) return ServiceResult.NotFound("User not found.");

        var current = await _users.GetRolesAsync(user);
        if (current.Count > 0) await _users.RemoveFromRolesAsync(user, current);
        var res = await _users.AddToRoleAsync(user, newRole);
        if (!res.Succeeded) return ServiceResult.Fail(string.Join(" ", res.Errors.Select(e => e.Description)));
        await _users.UpdateSecurityStampAsync(user);
        return ServiceResult.Ok();
    }
}
