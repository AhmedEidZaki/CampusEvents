using CampusEvents.Core.Abstractions;
using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Services;
using CampusEvents.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Web.Controllers;

[Authorize(Roles = Roles.Organizer + "," + Roles.Admin)]
public class OrganizerController : Controller
{
    private readonly IEventService _events;
    private readonly IRegistrationService _regs;
    private readonly IApplicationDbContext _db;

    public OrganizerController(IEventService events, IRegistrationService regs, IApplicationDbContext db)
    {
        _events = events;
        _regs = regs;
        _db = db;
    }

    public async Task<IActionResult> Index() => View(await _events.GetOrganizerEventsAsync(User.CurrentUserId()));

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCategories();
        return View("Form", new EventInput());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventInput input)
    {
        if (ModelState.IsValid)
        {
            var res = await _events.CreateAsync(input, User.CurrentUserId());
            if (res.Succeeded)
            {
                TempData["Success"] = "Event saved as a draft. Submit it for publishing when it is ready.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", res.Error!);
        }
        await LoadCategories();
        return View("Form", input);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var res = await _events.GetDetailsAsync(id, User.ToActor());
        if (!res.Succeeded) return NotFound();
        var ev = res.Value!;
        if (!User.IsInRole(Roles.Admin) && ev.OrganizerId != User.CurrentUserId()) return Forbid();

        ViewBag.EventId = id;
        await LoadCategories();
        return View("Form", new EventInput
        {
            Title = ev.Title, Description = ev.Description, Venue = ev.Venue,
            StartDate = ev.StartDate, EndDate = ev.EndDate, Capacity = ev.Capacity, CategoryId = ev.CategoryId
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EventInput input)
    {
        if (ModelState.IsValid)
        {
            var res = await _events.UpdateAsync(id, input, User.ToActor());
            if (res.Succeeded)
            {
                TempData["Success"] = "Event updated.";
                return User.IsInRole(Roles.Admin) ? RedirectToAction("Events", "Admin") : RedirectToAction(nameof(Index));
            }
            if (res.Kind == ErrorKind.Forbidden) return Forbid();
            if (res.Kind == ErrorKind.NotFound) return NotFound();
            ModelState.AddModelError("", res.Error!);
        }
        ViewBag.EventId = id;
        await LoadCategories();
        return View("Form", input);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id) => Flash(await _events.SubmitForPublishAsync(id, User.ToActor()), "Event submitted for admin approval.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var res = await _events.CancelAsync(id, User.ToActor());
        if (res.Kind == ErrorKind.Forbidden) return Forbid();
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Event cancelled." : res.Error;
        return User.IsInRole(Roles.Admin) ? RedirectToAction("Events", "Admin") : RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Registrations(int id)
    {
        var details = await _events.GetDetailsAsync(id, User.ToActor());
        var res = await _regs.GetForEventAsync(id, User.ToActor());
        if (res.Kind == ErrorKind.Forbidden) return Forbid();
        if (!res.Succeeded || !details.Succeeded) return NotFound();
        ViewBag.EventTitle = details.Value!.Title;
        ViewBag.EventId = id;
        return View(res.Value);
    }

    private IActionResult Flash(ServiceResult res, string success)
    {
        if (res.Kind == ErrorKind.Forbidden) return Forbid();
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? success : res.Error;
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCategories() =>
        ViewBag.Categories = new SelectList(await _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
}
