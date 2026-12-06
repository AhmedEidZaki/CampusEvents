using CampusEvents.Core.Common;
using CampusEvents.Core.Enums;
using CampusEvents.Core.Services;
using CampusEvents.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusEvents.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private readonly IAdminService _admin;
    private readonly IEventService _events;

    public AdminController(IAdminService admin, IEventService events)
    {
        _admin = admin;
        _events = events;
    }

    public async Task<IActionResult> Dashboard() => View(await _admin.GetStatsAsync());

    public async Task<IActionResult> Users() => View(await _admin.GetUsersAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(string id, bool active)
    {
        var res = await _admin.SetActiveAsync(id, active, User.CurrentUserId());
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "User updated." : res.Error;
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        var res = await _admin.ChangeRoleAsync(id, role, User.CurrentUserId());
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Role updated." : res.Error;
        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> Events(EventStatus? status)
    {
        ViewBag.Status = status;
        return View(await _events.GetAllAsync(status));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var res = await _events.ApproveAsync(id, User.ToActor());
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Event approved and published." : res.Error;
        return RedirectToAction(nameof(Events), new { status = EventStatus.Pending });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id)
    {
        var res = await _events.RejectAsync(id, User.ToActor());
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Event sent back to draft." : res.Error;
        return RedirectToAction(nameof(Events), new { status = EventStatus.Pending });
    }
}
