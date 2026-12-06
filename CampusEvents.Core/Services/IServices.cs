using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Enums;

namespace CampusEvents.Core.Services;

public interface IEventService
{
    Task<PagedResult<EventListItem>> SearchAsync(EventFilter filter, CancellationToken ct = default);
    Task<ServiceResult<EventDetails>> GetDetailsAsync(int id, Actor? viewer, CancellationToken ct = default);
    Task<List<EventListItem>> GetOrganizerEventsAsync(string organizerId, CancellationToken ct = default);
    Task<List<EventListItem>> GetAllAsync(EventStatus? status, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(EventInput input, string organizerId, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(int id, EventInput input, Actor actor, CancellationToken ct = default);
    /// <summary>FR-08: Draft -> Pending (waits for admin approval, OD-02).</summary>
    Task<ServiceResult> SubmitForPublishAsync(int id, Actor actor, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int id, Actor actor, CancellationToken ct = default);
    Task<ServiceResult> ApproveAsync(int id, Actor actor, CancellationToken ct = default);
    Task<ServiceResult> RejectAsync(int id, Actor actor, CancellationToken ct = default);
}

public interface IRegistrationService
{
    Task<ServiceResult> RegisterAsync(int eventId, string studentId, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int eventId, string studentId, CancellationToken ct = default);
    Task<bool> IsRegisteredAsync(int eventId, string studentId, CancellationToken ct = default);
    Task<List<MyRegistrationItem>> GetMyRegistrationsAsync(string studentId, CancellationToken ct = default);
    Task<ServiceResult<List<EventRegistrationItem>>> GetForEventAsync(int eventId, Actor actor, CancellationToken ct = default);
}

public interface IAdminService
{
    Task<DashboardStats> GetStatsAsync(CancellationToken ct = default);
    Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default);
    Task<ServiceResult> SetActiveAsync(string targetUserId, bool active, string currentUserId);
    Task<ServiceResult> ChangeRoleAsync(string targetUserId, string newRole, string currentUserId);
}
