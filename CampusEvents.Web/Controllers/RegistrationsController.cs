using CampusEvents.Core.Common;
using CampusEvents.Core.Services;
using CampusEvents.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Web.Controllers;

[Authorize(Roles = Roles.Student)]
public class RegistrationsController : Controller
{
    private readonly IRegistrationService _regs;
    public RegistrationsController(IRegistrationService regs) => _regs = regs;

    public async Task<IActionResult> My() => View(await _regs.GetMyRegistrationsAsync(User.CurrentUserId()));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int eventId)
    {
        var res = await _regs.RegisterAsync(eventId, User.CurrentUserId());
        if (res.Succeeded) TempData["Success"] = "You are registered for this event.";
        else TempData["Error"] = res.Error;
        return RedirectToAction("Details", "Events", new { id = eventId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int eventId, string? returnTo = null)
    {
        var res = await _regs.CancelAsync(eventId, User.CurrentUserId());
        if (res.Succeeded) TempData["Success"] = "Your registration has been cancelled.";
        else TempData["Error"] = res.Error;
        return returnTo == "my" ? RedirectToAction(nameof(My)) : RedirectToAction("Details", "Events", new { id = eventId });
    }
}
