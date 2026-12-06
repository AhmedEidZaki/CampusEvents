using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Enums;
using CampusEvents.Core.Services;
using CampusEvents.Web.Infrastructure;
using CampusEvents.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Web.Controllers;

public class EventsController : Controller
{
    private readonly IEventService _events;
    private readonly IRegistrationService _regs;
    private readonly IApplicationDbContext _db;

    public EventsController(IEventService events, IRegistrationService regs, IApplicationDbContext db)
    {
        _events = events;
        _regs = regs;
        _db = db;
    }

    public async Task<IActionResult> Index([FromQuery] EventFilter filter)
    {
        var vm = new EventSearchViewModel
        {
            Filter = filter,
            Result = await _events.SearchAsync(filter),
            Categories = await _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var viewer = User.Identity?.IsAuthenticated == true ? User.ToActor() : null;
        var res = await _events.GetDetailsAsync(id, viewer);
        if (!res.Succeeded) return NotFound();

        var ev = res.Value!;
        var isStudent = User.IsInRole(Roles.Student);
        var registered = isStudent && await _regs.IsRegisteredAsync(id, User.CurrentUserId());
        return View(new EventDetailsViewModel
        {
            Event = ev,
            IsRegistered = registered,
            CanRegister = isStudent && !registered && ev.Status == EventStatus.Published && !ev.IsEnded && ev.RemainingSeats > 0
        });
    }
}
