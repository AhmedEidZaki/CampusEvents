using System.ComponentModel.DataAnnotations;
using CampusEvents.Core.Enums;

namespace CampusEvents.Core.Dtos;

public class EventInput
{
    [Required, StringLength(150)] public string Title { get; set; } = string.Empty;
    [Required, StringLength(4000)] public string Description { get; set; } = string.Empty;
    [Required, StringLength(200)] public string Venue { get; set; } = string.Empty;
    [Display(Name = "Start")] public DateTime StartDate { get; set; } = DateTime.Today.AddDays(7).AddHours(10);
    [Display(Name = "End")] public DateTime EndDate { get; set; } = DateTime.Today.AddDays(7).AddHours(12);
    [Range(1, 100000)] public int Capacity { get; set; } = 50;
    [Display(Name = "Category")] public int CategoryId { get; set; }
}

public class EventFilter
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool AvailableOnly { get; set; }
    public bool IncludePast { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 9;
}

public class EventListItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Venue { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string OrganizerName { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int RemainingSeats { get; set; }
    public EventStatus Status { get; set; }
}

public class EventDetails : EventListItem
{
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string OrganizerId { get; set; } = string.Empty;
    public bool IsEnded { get; set; }
}

public class MyRegistrationItem
{
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public string Venue { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public EventStatus EventStatus { get; set; }
    public RegistrationStatus Status { get; set; }
    public DateTime RegisteredAt { get; set; }
}

public class EventRegistrationItem
{
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public RegistrationStatus Status { get; set; }
    public DateTime RegisteredAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

public class DashboardStats
{
    public int TotalUsers { get; set; }
    public int TotalEvents { get; set; }
    public int PublishedEvents { get; set; }
    public int PendingEvents { get; set; }
    public int CancelledEvents { get; set; }
    public int UpcomingEvents { get; set; }
    public int ActiveRegistrations { get; set; }
}

public class UserListItem
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
