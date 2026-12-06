using CampusEvents.Core.Enums;

namespace CampusEvents.Core.Entities;

public class EventRegistration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Registered;
    public DateTime RegisteredAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    /// <summary>Reserved for OD-03 (attendance). Not used in the MVP.</summary>
    public DateTime? AttendedAt { get; set; }

    public Event? Event { get; set; }
    public ApplicationUser? Student { get; set; }
}
