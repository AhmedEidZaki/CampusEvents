using System.ComponentModel.DataAnnotations;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Entities;

namespace CampusEvents.Web.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    [Display(Name = "Remember me")] public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)] public string Password { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(Password)), Display(Name = "Confirm password")] public string ConfirmPassword { get; set; } = "";
}

public class EventSearchViewModel
{
    public EventFilter Filter { get; set; } = new();
    public PagedResult<EventListItem> Result { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
}

public class EventDetailsViewModel
{
    public EventDetails Event { get; set; } = new();
    public bool IsRegistered { get; set; }
    public bool CanRegister { get; set; }
}
