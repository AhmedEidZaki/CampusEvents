using CampusEvents.Core.Common;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using CampusEvents.Core.Services;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace CampusEvents.Tests;

public class AdminServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly Mock<UserManager<ApplicationUser>> _users;

    public AdminServiceTests()
    {
        // UserManager has no parameterless constructor, so we mock it with dummy dependencies.
        _users = new Mock<UserManager<ApplicationUser>>(
            new Mock<IUserStore<ApplicationUser>>().Object,
            null!, null!, null!, null!, null!, null!, null!, null!);
    }

    public void Dispose() => _t.Dispose();

    private AdminService Sut => new(_t.Db, _users.Object, _t.Clock);

    // =============== Dashboard counts (FR-16) ===============

    [Fact]
    public async Task GetStats_CountsUsersEventsAndActiveRegistrations()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2");
        var cat = _t.AddCategory();
        var published = _t.AddEvent("org1", cat.Id, EventStatus.Published);                     // upcoming
        _t.AddEvent("org1", cat.Id, EventStatus.Published,
            start: _t.Clock.Now.AddDays(-3), end: _t.Clock.Now.AddDays(-2));                    // published but past
        _t.AddEvent("org1", cat.Id, EventStatus.Pending);
        _t.AddEvent("org1", cat.Id, EventStatus.Cancelled);
        _t.AddEvent("org1", cat.Id, EventStatus.Draft);
        _t.AddRegistration(published.Id, "s1");
        _t.AddRegistration(published.Id, "s2", RegistrationStatus.Cancelled);

        var stats = await Sut.GetStatsAsync();

        Assert.Equal(3, stats.TotalUsers);
        Assert.Equal(5, stats.TotalEvents);
        Assert.Equal(2, stats.PublishedEvents);
        Assert.Equal(1, stats.PendingEvents);
        Assert.Equal(1, stats.CancelledEvents);
        Assert.Equal(1, stats.UpcomingEvents);
        Assert.Equal(1, stats.ActiveRegistrations);
    }

    [Fact]
    public async Task GetStats_OnEmptyDatabase_ReturnsZeros()
    {
        var stats = await Sut.GetStatsAsync();

        Assert.Equal(0, stats.TotalUsers);
        Assert.Equal(0, stats.TotalEvents);
        Assert.Equal(0, stats.ActiveRegistrations);
    }

    // =============== Activate / deactivate (FR-14) ===============

    [Fact]
    public async Task SetActive_OnYourOwnAccount_IsRejected()
    {
        var result = await Sut.SetActiveAsync("admin1", false, currentUserId: "admin1");

        Assert.False(result.Succeeded);
        _users.Verify(m => m.UpdateAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Fact]
    public async Task SetActive_ForUnknownUser_ReturnsNotFound()
    {
        _users.Setup(m => m.FindByIdAsync("ghost")).ReturnsAsync((ApplicationUser?)null);

        var result = await Sut.SetActiveAsync("ghost", false, "admin1");

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task SetActive_Deactivate_UpdatesUser_AndInvalidatesSessions()
    {
        var user = new ApplicationUser { Id = "s1", IsActive = true };
        _users.Setup(m => m.FindByIdAsync("s1")).ReturnsAsync(user);
        _users.Setup(m => m.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);
        _users.Setup(m => m.UpdateSecurityStampAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await Sut.SetActiveAsync("s1", false, "admin1");

        Assert.True(result.Succeeded);
        Assert.False(user.IsActive);
        _users.Verify(m => m.UpdateSecurityStampAsync(user), Times.Once);
    }

    [Fact]
    public async Task SetActive_WhenIdentityUpdateFails_ReturnsErrorMessage()
    {
        var user = new ApplicationUser { Id = "s1" };
        _users.Setup(m => m.FindByIdAsync("s1")).ReturnsAsync(user);
        _users.Setup(m => m.UpdateAsync(user))
              .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Boom" }));

        var result = await Sut.SetActiveAsync("s1", false, "admin1");

        Assert.False(result.Succeeded);
        Assert.Contains("Boom", result.Error);
    }

    // =============== Change role (FR-02, FR-14) ===============

    [Fact]
    public async Task ChangeRole_ToUnknownRole_IsRejected()
    {
        var result = await Sut.ChangeRoleAsync("s1", "SuperUser", "admin1");

        Assert.False(result.Succeeded);
        Assert.Equal("Unknown role.", result.Error);
    }

    [Fact]
    public async Task ChangeRole_OnYourOwnAccount_IsRejected()
    {
        var result = await Sut.ChangeRoleAsync("admin1", Roles.Student, "admin1");

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ChangeRole_ForUnknownUser_ReturnsNotFound()
    {
        _users.Setup(m => m.FindByIdAsync("ghost")).ReturnsAsync((ApplicationUser?)null);

        var result = await Sut.ChangeRoleAsync("ghost", Roles.Organizer, "admin1");

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task ChangeRole_ReplacesTheOldRoleWithTheNewOne()
    {
        var user = new ApplicationUser { Id = "s1" };
        _users.Setup(m => m.FindByIdAsync("s1")).ReturnsAsync(user);
        _users.Setup(m => m.GetRolesAsync(user)).ReturnsAsync((IList<string>)new List<string> { Roles.Student });
        _users.Setup(m => m.RemoveFromRolesAsync(user, It.IsAny<IEnumerable<string>>())).ReturnsAsync(IdentityResult.Success);
        _users.Setup(m => m.AddToRoleAsync(user, Roles.Organizer)).ReturnsAsync(IdentityResult.Success);
        _users.Setup(m => m.UpdateSecurityStampAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await Sut.ChangeRoleAsync("s1", Roles.Organizer, "admin1");

        Assert.True(result.Succeeded);
        _users.Verify(m => m.RemoveFromRolesAsync(user, It.IsAny<IEnumerable<string>>()), Times.Once);
        _users.Verify(m => m.AddToRoleAsync(user, Roles.Organizer), Times.Once);
    }

    [Fact]
    public async Task ChangeRole_ForUserWithNoRole_DoesNotTryToRemoveRoles_EdgeCase()
    {
        var user = new ApplicationUser { Id = "s1" };
        _users.Setup(m => m.FindByIdAsync("s1")).ReturnsAsync(user);
        _users.Setup(m => m.GetRolesAsync(user)).ReturnsAsync((IList<string>)new List<string>());
        _users.Setup(m => m.AddToRoleAsync(user, Roles.Student)).ReturnsAsync(IdentityResult.Success);
        _users.Setup(m => m.UpdateSecurityStampAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await Sut.ChangeRoleAsync("s1", Roles.Student, "admin1");

        Assert.True(result.Succeeded);
        _users.Verify(m => m.RemoveFromRolesAsync(It.IsAny<ApplicationUser>(), It.IsAny<IEnumerable<string>>()), Times.Never);
    }
}
