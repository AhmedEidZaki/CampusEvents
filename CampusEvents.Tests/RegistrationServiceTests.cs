using CampusEvents.Core.Common;
using CampusEvents.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Tests;

public class RegistrationServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    public void Dispose() => _t.Dispose();

    // Common arrangement: one organizer, one category, one students list.
    private (int eventId, int categoryId) Arrange(int capacity = 10, EventStatus status = EventStatus.Published)
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2"); _t.AddUser("s3");
        var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, status, capacity);
        return (ev.Id, cat.Id);
    }

    // =============== Register (FR-11) ===============

    [Fact]
    public async Task Register_ForOpenEvent_Succeeds_AndStatusIsRegistered()
    {
        var (eventId, _) = Arrange();

        var result = await _t.Registrations.RegisterAsync(eventId, "s1");

        Assert.True(result.Succeeded);
        var reg = await _t.Db.Registrations.AsNoTracking().SingleAsync();
        Assert.Equal(RegistrationStatus.Registered, reg.Status);
        Assert.Equal("s1", reg.StudentId);
        Assert.Equal(_t.Clock.Now, reg.RegisteredAt);
        Assert.True(await _t.Registrations.IsRegisteredAsync(eventId, "s1"));
    }

    [Fact]
    public async Task Register_Twice_IsRejected_AndOnlyOneRowExists_BR02()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");

        var second = await _t.Registrations.RegisterAsync(eventId, "s1");

        Assert.False(second.Succeeded);
        Assert.Contains("already registered", second.Error);
        Assert.Equal(1, await _t.Db.Registrations.CountAsync());
    }

    [Fact]
    public async Task Register_WhenEventIsFull_IsRejected_BR03()
    {
        var (eventId, _) = Arrange(capacity: 1);
        await _t.Registrations.RegisterAsync(eventId, "s1");

        var result = await _t.Registrations.RegisterAsync(eventId, "s2");

        Assert.False(result.Succeeded);
        Assert.Contains("full", result.Error);
        Assert.Equal(1, await _t.Db.Registrations.CountAsync());
    }

    [Fact]
    public async Task Register_NeverExceedsCapacity_WhenManyStudentsTry_BR07()
    {
        var (eventId, _) = Arrange(capacity: 2);

        var results = new[]
        {
            await _t.Registrations.RegisterAsync(eventId, "s1"),
            await _t.Registrations.RegisterAsync(eventId, "s2"),
            await _t.Registrations.RegisterAsync(eventId, "s3")
        };

        Assert.Equal(2, results.Count(r => r.Succeeded));
        Assert.Equal(2, await _t.Db.Registrations.CountAsync(r => r.Status == RegistrationStatus.Registered));
    }

    [Fact]
    public async Task Register_ForCancelledEvent_IsRejected_BR04()
    {
        var (eventId, _) = Arrange(status: EventStatus.Cancelled);

        var result = await _t.Registrations.RegisterAsync(eventId, "s1");

        Assert.False(result.Succeeded);
        Assert.Contains("cancelled", result.Error);
        Assert.Empty(_t.Db.Registrations);
    }

    [Fact]
    public async Task Register_ForEndedEvent_IsRejected_BR05()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, start: _t.Clock.Now.AddDays(-2), end: _t.Clock.Now.AddDays(-1));

        var result = await _t.Registrations.RegisterAsync(ev.Id, "s1");

        Assert.False(result.Succeeded);
        Assert.Contains("ended", result.Error);
    }

    [Fact]
    public async Task Register_WhenEventEndsExactlyNow_IsStillAllowed_EdgeCase()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, start: _t.Clock.Now.AddHours(-2), end: _t.Clock.Now);

        var result = await _t.Registrations.RegisterAsync(ev.Id, "s1");

        Assert.True(result.Succeeded); // rule is "EndDate < now" => ended only after the end time passes
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Pending)]
    public async Task Register_ForUnpublishedEvent_IsRejected(EventStatus status)
    {
        var (eventId, _) = Arrange(status: status);

        var result = await _t.Registrations.RegisterAsync(eventId, "s1");

        Assert.False(result.Succeeded);
        Assert.Contains("not open", result.Error);
    }

    [Fact]
    public async Task Register_ForMissingEvent_ReturnsNotFound()
    {
        _t.AddUser("s1");

        var result = await _t.Registrations.RegisterAsync(9999, "s1");

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    // =============== Cancel registration (FR-12, FR-13) ===============

    [Fact]
    public async Task Cancel_ActiveRegistration_SetsCancelledStatusAndTimestamp()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");
        _t.Clock.Now = _t.Clock.Now.AddHours(1);

        var result = await _t.Registrations.CancelAsync(eventId, "s1");

        Assert.True(result.Succeeded);
        var reg = await _t.Db.Registrations.AsNoTracking().SingleAsync();
        Assert.Equal(RegistrationStatus.Cancelled, reg.Status);
        Assert.Equal(_t.Clock.Now, reg.CancelledAt);
        Assert.False(await _t.Registrations.IsRegisteredAsync(eventId, "s1"));
    }

    [Fact]
    public async Task Cancel_WithoutRegistration_ReturnsNotFound()
    {
        var (eventId, _) = Arrange();

        var result = await _t.Registrations.CancelAsync(eventId, "s1");

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelledRegistration_ReturnsNotFound()
    {
        var (eventId, _) = Arrange();
        _t.AddRegistration(eventId, "s1", RegistrationStatus.Cancelled);

        var result = await _t.Registrations.CancelAsync(eventId, "s1");

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task Cancel_OnlyAffectsTheCallingStudent()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");
        await _t.Registrations.RegisterAsync(eventId, "s2");

        await _t.Registrations.CancelAsync(eventId, "s1");

        Assert.False(await _t.Registrations.IsRegisteredAsync(eventId, "s1"));
        Assert.True(await _t.Registrations.IsRegisteredAsync(eventId, "s2"));
    }

    [Fact]
    public async Task Cancel_FreesTheSeat_SoAnotherStudentCanRegister()
    {
        var (eventId, _) = Arrange(capacity: 1);
        await _t.Registrations.RegisterAsync(eventId, "s1");
        Assert.False((await _t.Registrations.RegisterAsync(eventId, "s2")).Succeeded);

        await _t.Registrations.CancelAsync(eventId, "s1");
        var result = await _t.Registrations.RegisterAsync(eventId, "s2");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Reregister_AfterCancel_ReusesTheSameRow_AndClearsCancelledAt()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");
        await _t.Registrations.CancelAsync(eventId, "s1");

        var result = await _t.Registrations.RegisterAsync(eventId, "s1");

        Assert.True(result.Succeeded);
        var reg = await _t.Db.Registrations.AsNoTracking().SingleAsync(); // still exactly one row (BR-02)
        Assert.Equal(RegistrationStatus.Registered, reg.Status);
        Assert.Null(reg.CancelledAt);
    }

    // =============== Lists & permissions (FR-10, NFR-02) ===============

    [Fact]
    public async Task GetMyRegistrations_ReturnsOnlyTheStudentsOwnRegistrations()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");
        await _t.Registrations.RegisterAsync(eventId, "s2");

        var mine = await _t.Registrations.GetMyRegistrationsAsync("s1");

        Assert.Single(mine);
        Assert.Equal(eventId, mine[0].EventId);
    }

    [Fact]
    public async Task GetMyRegistrations_ForStudentWithNone_ReturnsEmptyList()
    {
        Arrange();

        var mine = await _t.Registrations.GetMyRegistrationsAsync("s3");

        Assert.Empty(mine);
    }

    [Fact]
    public async Task GetForEvent_ByOwner_ReturnsAllRegistrations()
    {
        var (eventId, _) = Arrange();
        await _t.Registrations.RegisterAsync(eventId, "s1");
        await _t.Registrations.RegisterAsync(eventId, "s2");

        var result = await _t.Registrations.GetForEventAsync(eventId, new Actor("org1", false));

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.Count);
    }

    [Fact]
    public async Task GetForEvent_ByAdmin_Succeeds()
    {
        var (eventId, _) = Arrange();

        var result = await _t.Registrations.GetForEventAsync(eventId, new Actor("admin1", true));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task GetForEvent_ByAnotherOrganizer_IsForbidden()
    {
        var (eventId, _) = Arrange();
        _t.AddUser("org2");

        var result = await _t.Registrations.GetForEventAsync(eventId, new Actor("org2", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task GetForEvent_ForMissingEvent_ReturnsNotFound()
    {
        var result = await _t.Registrations.GetForEventAsync(9999, new Actor("admin1", true));

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    // =============== Database-level safety nets (NFR-06) ===============

    [Fact]
    public void Database_RejectsDuplicateRegistration_EvenIfServiceIsBypassed()
    {
        var (eventId, _) = Arrange();
        _t.AddRegistration(eventId, "s1");

        Assert.Throws<DbUpdateException>(() => _t.AddRegistration(eventId, "s1"));
    }

    [Fact]
    public void Database_RejectsEventWithZeroCapacity_CheckConstraint()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();

        Assert.Throws<DbUpdateException>(() => _t.AddEvent("org1", cat.Id, capacity: 0));
    }

    [Fact]
    public void Database_RejectsEventEndingBeforeItStarts_CheckConstraint()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var start = _t.Clock.Now.AddDays(1);

        Assert.Throws<DbUpdateException>(() => _t.AddEvent("org1", cat.Id, start: start, end: start.AddHours(-1)));
    }

    [Fact]
    public void Database_RejectsDuplicateCategoryName_UniqueIndex()
    {
        _t.AddCategory("Workshop");

        Assert.Throws<DbUpdateException>(() => _t.AddCategory("Workshop"));
    }
}
