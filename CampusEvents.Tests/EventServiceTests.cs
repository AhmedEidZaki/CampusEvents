using CampusEvents.Core.Common;
using CampusEvents.Core.Dtos;
using CampusEvents.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Tests;

public class EventServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    public void Dispose() => _t.Dispose();

    // =============== Create (FR-06, BR-01, BR-08) ===============

    [Fact]
    public async Task Create_WithValidInput_CreatesDraftEventOwnedByOrganizer()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();

        var result = await _t.Events.CreateAsync(_t.ValidInput(cat.Id), "org1");

        Assert.True(result.Succeeded);
        var saved = await _t.Db.Events.SingleAsync(e => e.Id == result.Value);
        Assert.Equal(EventStatus.Draft, saved.Status);
        Assert.Equal("org1", saved.OrganizerId);
    }

    [Fact]
    public async Task Create_TrimsWhitespaceFromTextFields()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var input = _t.ValidInput(cat.Id);
        input.Title = "  Hackathon  ";

        var result = await _t.Events.CreateAsync(input, "org1");

        var saved = await _t.Db.Events.SingleAsync(e => e.Id == result.Value);
        Assert.Equal("Hackathon", saved.Title);
    }

    [Theory]
    [InlineData("", "desc", "venue", "Title is required.")]
    [InlineData("   ", "desc", "venue", "Title is required.")]
    [InlineData("title", "", "venue", "Description is required.")]
    [InlineData("title", "desc", "", "Venue is required.")]
    [InlineData("title", "desc", "   ", "Venue is required.")]
    public async Task Create_WithMissingRequiredField_Fails(string title, string desc, string venue, string expectedError)
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var input = _t.ValidInput(cat.Id);
        input.Title = title; input.Description = desc; input.Venue = venue;

        var result = await _t.Events.CreateAsync(input, "org1");

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorKind.Validation, result.Kind);
        Assert.Equal(expectedError, result.Error);
        Assert.Empty(_t.Db.Events);
    }

    [Fact]
    public async Task Create_WithEndBeforeStart_Fails()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var input = _t.ValidInput(cat.Id);
        input.EndDate = input.StartDate.AddHours(-1);

        var result = await _t.Events.CreateAsync(input, "org1");

        Assert.False(result.Succeeded);
        Assert.Contains("End date", result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Create_WithNonPositiveCapacity_Fails(int capacity)
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var input = _t.ValidInput(cat.Id);
        input.Capacity = capacity;

        var result = await _t.Events.CreateAsync(input, "org1");

        Assert.False(result.Succeeded);
        Assert.Contains("Capacity", result.Error);
    }

    [Fact]
    public async Task Create_WithUnknownCategory_Fails()
    {
        _t.AddUser("org1");

        var result = await _t.Events.CreateAsync(_t.ValidInput(categoryId: 999), "org1");

        Assert.False(result.Succeeded);
        Assert.Contains("category", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    // =============== Update (FR-07, BR-06, BR-07) ===============

    [Fact]
    public async Task Update_ByOwner_Succeeds()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Draft);
        var input = _t.ValidInput(cat.Id); input.Title = "New title";

        var result = await _t.Events.UpdateAsync(ev.Id, input, new Actor("org1", false));

        Assert.True(result.Succeeded);
        Assert.Equal("New title", (await _t.Db.Events.AsNoTracking().SingleAsync()).Title);
    }

    [Fact]
    public async Task Update_ByAdministrator_Succeeds()
    {
        _t.AddUser("org1"); _t.AddUser("admin1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id);

        var result = await _t.Events.UpdateAsync(ev.Id, _t.ValidInput(cat.Id), new Actor("admin1", true));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Update_ByAnotherOrganizer_IsForbidden_AndDataIsUnchanged()
    {
        _t.AddUser("org1"); _t.AddUser("org2"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, title: "Original");
        var input = _t.ValidInput(cat.Id); input.Title = "Hacked";

        var result = await _t.Events.UpdateAsync(ev.Id, input, new Actor("org2", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
        Assert.Equal("Original", (await _t.Db.Events.AsNoTracking().SingleAsync()).Title);
    }

    [Fact]
    public async Task Update_MissingEvent_ReturnsNotFound()
    {
        var cat = _t.AddCategory();

        var result = await _t.Events.UpdateAsync(12345, _t.ValidInput(cat.Id), new Actor("anyone", true));

        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task Update_CancelledEvent_Fails()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Cancelled);

        var result = await _t.Events.UpdateAsync(ev.Id, _t.ValidInput(cat.Id), new Actor("org1", false));

        Assert.False(result.Succeeded);
        Assert.Contains("Cancelled", result.Error);
    }

    [Fact]
    public async Task Update_CapacityBelowCurrentRegistrations_Fails()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2"); _t.AddUser("s3");
        var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, capacity: 10);
        _t.AddRegistration(ev.Id, "s1"); _t.AddRegistration(ev.Id, "s2"); _t.AddRegistration(ev.Id, "s3");
        var input = _t.ValidInput(cat.Id); input.Capacity = 2;

        var result = await _t.Events.UpdateAsync(ev.Id, input, new Actor("org1", false));

        Assert.False(result.Succeeded);
        Assert.Contains("3", result.Error);
    }

    [Fact]
    public async Task Update_CapacityEqualToCurrentRegistrations_Succeeds_EdgeCase()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2");
        var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, capacity: 10);
        _t.AddRegistration(ev.Id, "s1"); _t.AddRegistration(ev.Id, "s2");
        var input = _t.ValidInput(cat.Id); input.Capacity = 2;

        var result = await _t.Events.UpdateAsync(ev.Id, input, new Actor("org1", false));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Update_CancelledRegistrationsDoNotCountTowardsCapacityLimit()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2");
        var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, capacity: 10);
        _t.AddRegistration(ev.Id, "s1");
        _t.AddRegistration(ev.Id, "s2", RegistrationStatus.Cancelled);
        var input = _t.ValidInput(cat.Id); input.Capacity = 1;

        var result = await _t.Events.UpdateAsync(ev.Id, input, new Actor("org1", false));

        Assert.True(result.Succeeded);
    }

    // =============== Publish / approval workflow (FR-08, FR-15, OD-02) ===============

    [Fact]
    public async Task SubmitForPublish_DraftEvent_BecomesPending()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Draft);

        var result = await _t.Events.SubmitForPublishAsync(ev.Id, new Actor("org1", false));

        Assert.True(result.Succeeded);
        Assert.Equal(EventStatus.Pending, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task SubmitForPublish_ByNonOwner_IsForbidden()
    {
        _t.AddUser("org1"); _t.AddUser("org2"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Draft);

        var result = await _t.Events.SubmitForPublishAsync(ev.Id, new Actor("org2", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
    }

    [Theory]
    [InlineData(EventStatus.Pending)]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.Cancelled)]
    public async Task SubmitForPublish_WhenNotDraft_Fails(EventStatus status)
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, status);

        var result = await _t.Events.SubmitForPublishAsync(ev.Id, new Actor("org1", false));

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorKind.Validation, result.Kind);
    }

    [Fact]
    public async Task Approve_PendingEventByAdmin_BecomesPublished()
    {
        _t.AddUser("org1"); _t.AddUser("admin1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Pending);

        var result = await _t.Events.ApproveAsync(ev.Id, new Actor("admin1", true));

        Assert.True(result.Succeeded);
        Assert.Equal(EventStatus.Published, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Approve_ByNonAdmin_IsForbidden_EvenIfOwner()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Pending);

        var result = await _t.Events.ApproveAsync(ev.Id, new Actor("org1", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
        Assert.Equal(EventStatus.Pending, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Approve_EventThatIsNotPending_Fails()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Draft);

        var result = await _t.Events.ApproveAsync(ev.Id, new Actor("admin1", true));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Approve_MissingEvent_ReturnsNotFound()
    {
        var result = await _t.Events.ApproveAsync(999, new Actor("admin1", true));
        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task Reject_PendingEventByAdmin_ReturnsToDraft()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Pending);

        var result = await _t.Events.RejectAsync(ev.Id, new Actor("admin1", true));

        Assert.True(result.Succeeded);
        Assert.Equal(EventStatus.Draft, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Reject_ByNonAdmin_IsForbidden()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Pending);

        var result = await _t.Events.RejectAsync(ev.Id, new Actor("org1", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
    }

    // =============== Cancel event (FR-09) ===============

    [Fact]
    public async Task Cancel_ByOwner_SetsStatusCancelled_AndKeepsRegistrations()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id);
        _t.AddRegistration(ev.Id, "s1");

        var result = await _t.Events.CancelAsync(ev.Id, new Actor("org1", false));

        Assert.True(result.Succeeded);
        Assert.Equal(EventStatus.Cancelled, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, await _t.Db.Registrations.CountAsync()); // OD-06: registrations are kept
    }

    [Fact]
    public async Task Cancel_ByAnotherOrganizer_IsForbidden()
    {
        _t.AddUser("org1"); _t.AddUser("org2"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id);

        var result = await _t.Events.CancelAsync(ev.Id, new Actor("org2", false));

        Assert.Equal(ErrorKind.Forbidden, result.Kind);
        Assert.Equal(EventStatus.Published, (await _t.Db.Events.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelledEvent_Fails()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Cancelled);

        var result = await _t.Events.CancelAsync(ev.Id, new Actor("org1", false));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Cancel_MissingEvent_ReturnsNotFound()
    {
        var result = await _t.Events.CancelAsync(999, new Actor("admin1", true));
        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    // =============== Search & filter (FR-03, FR-04) ===============

    [Fact]
    public async Task Search_ReturnsOnlyPublishedUpcomingEvents()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        _t.AddEvent("org1", cat.Id, EventStatus.Published, title: "Visible");
        _t.AddEvent("org1", cat.Id, EventStatus.Draft, title: "Draft");
        _t.AddEvent("org1", cat.Id, EventStatus.Pending, title: "Pending");
        _t.AddEvent("org1", cat.Id, EventStatus.Cancelled, title: "Cancelled");
        _t.AddEvent("org1", cat.Id, EventStatus.Published, title: "Past",
            start: _t.Clock.Now.AddDays(-3), end: _t.Clock.Now.AddDays(-2));

        var page = await _t.Events.SearchAsync(new EventFilter());

        Assert.Single(page.Items);
        Assert.Equal("Visible", page.Items[0].Title);
    }

    [Fact]
    public async Task Search_IncludePast_ReturnsEndedPublishedEvents()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        _t.AddEvent("org1", cat.Id, title: "Past",
            start: _t.Clock.Now.AddDays(-3), end: _t.Clock.Now.AddDays(-2));

        var page = await _t.Events.SearchAsync(new EventFilter { IncludePast = true });

        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Search_ByText_MatchesTitleDescriptionOrVenue()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        _t.AddEvent("org1", cat.Id, title: "Python Workshop");
        _t.AddEvent("org1", cat.Id, title: "Chess", description: "Learn Python tricks");
        _t.AddEvent("org1", cat.Id, title: "Football", venue: "Python Stadium");
        _t.AddEvent("org1", cat.Id, title: "Painting");

        var page = await _t.Events.SearchAsync(new EventFilter { Search = "Python" });

        Assert.Equal(3, page.Total);
    }

    [Fact]
    public async Task Search_ByText_WithNoMatch_ReturnsEmptyResult()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        _t.AddEvent("org1", cat.Id);

        var page = await _t.Events.SearchAsync(new EventFilter { Search = "zzz-not-found" });

        Assert.Empty(page.Items);
        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task Search_ByCategory_ReturnsOnlyThatCategory()
    {
        _t.AddUser("org1");
        var workshop = _t.AddCategory("Workshop"); var sports = _t.AddCategory("Sports");
        _t.AddEvent("org1", workshop.Id, title: "W1");
        _t.AddEvent("org1", sports.Id, title: "S1");

        var page = await _t.Events.SearchAsync(new EventFilter { CategoryId = sports.Id });

        Assert.Single(page.Items);
        Assert.Equal("S1", page.Items[0].Title);
    }

    [Fact]
    public async Task Search_ByDateRange_ReturnsEventsInsideTheRange()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        _t.AddEvent("org1", cat.Id, title: "Soon", start: _t.Clock.Now.AddDays(2));
        _t.AddEvent("org1", cat.Id, title: "Later", start: _t.Clock.Now.AddDays(30));

        var page = await _t.Events.SearchAsync(new EventFilter
        {
            From = _t.Clock.Now.AddDays(1), To = _t.Clock.Now.AddDays(5)
        });

        Assert.Single(page.Items);
        Assert.Equal("Soon", page.Items[0].Title);
    }

    [Fact]
    public async Task Search_AvailableOnly_ExcludesFullEvents_ButCancelledRegistrationsFreeTheSeat()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2");
        var cat = _t.AddCategory();
        var full = _t.AddEvent("org1", cat.Id, capacity: 1, title: "Full");
        var freed = _t.AddEvent("org1", cat.Id, capacity: 1, title: "Freed");
        _t.AddRegistration(full.Id, "s1");
        _t.AddRegistration(freed.Id, "s2", RegistrationStatus.Cancelled);

        var page = await _t.Events.SearchAsync(new EventFilter { AvailableOnly = true });

        Assert.Single(page.Items);
        Assert.Equal("Freed", page.Items[0].Title);
    }

    [Fact]
    public async Task Search_Paging_ReturnsRequestedPage()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        for (var i = 1; i <= 5; i++) _t.AddEvent("org1", cat.Id, title: $"E{i}", start: _t.Clock.Now.AddDays(i));

        var page2 = await _t.Events.SearchAsync(new EventFilter { Page = 2, PageSize = 2 });

        Assert.Equal(5, page2.Total);
        Assert.Equal(3, page2.TotalPages);
        Assert.Equal(new[] { "E3", "E4" }, page2.Items.Select(i => i.Title));
    }

    // =============== Details (FR-05) ===============

    [Fact]
    public async Task GetDetails_ComputesRemainingSeats_IgnoringCancelledRegistrations()
    {
        _t.AddUser("org1"); _t.AddUser("s1"); _t.AddUser("s2"); _t.AddUser("s3");
        var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, capacity: 5);
        _t.AddRegistration(ev.Id, "s1"); _t.AddRegistration(ev.Id, "s2");
        _t.AddRegistration(ev.Id, "s3", RegistrationStatus.Cancelled);

        var result = await _t.Events.GetDetailsAsync(ev.Id, viewer: null);

        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Value!.RemainingSeats);
    }

    [Fact]
    public async Task GetDetails_DraftEvent_IsHiddenFromPublic_ButVisibleToOwnerAndAdmin()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, EventStatus.Draft);

        var anonymous = await _t.Events.GetDetailsAsync(ev.Id, null);
        var stranger = await _t.Events.GetDetailsAsync(ev.Id, new Actor("other", false));
        var owner = await _t.Events.GetDetailsAsync(ev.Id, new Actor("org1", false));
        var admin = await _t.Events.GetDetailsAsync(ev.Id, new Actor("admin1", true));

        Assert.Equal(ErrorKind.NotFound, anonymous.Kind);
        Assert.Equal(ErrorKind.NotFound, stranger.Kind);
        Assert.True(owner.Succeeded);
        Assert.True(admin.Succeeded);
    }

    [Fact]
    public async Task GetDetails_MissingEvent_ReturnsNotFound()
    {
        var result = await _t.Events.GetDetailsAsync(999, null);
        Assert.Equal(ErrorKind.NotFound, result.Kind);
    }

    [Fact]
    public async Task GetDetails_FlagsEndedEvents()
    {
        _t.AddUser("org1"); var cat = _t.AddCategory();
        var ev = _t.AddEvent("org1", cat.Id, start: _t.Clock.Now.AddDays(-2), end: _t.Clock.Now.AddDays(-1));

        var result = await _t.Events.GetDetailsAsync(ev.Id, null);

        Assert.True(result.Value!.IsEnded);
    }
}
