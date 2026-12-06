using CampusEvents.Core.Common;
using CampusEvents.Core.Entities;
using CampusEvents.Core.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusEvents.Data;

/// <summary>Sample data. Every demo password is "Pass@123". No real personal data.</summary>
public static class DbSeeder
{
    public const string DemoPassword = "Pass@123";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var r in Roles.All)
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));

        if (await db.Users.AnyAsync()) return; // already seeded

        var admin = await CreateUser(users, "Admin User", "admin@campus.test", Roles.Admin);
        var org1 = await CreateUser(users, "Sara Organizer", "organizer1@campus.test", Roles.Organizer);
        var org2 = await CreateUser(users, "Omar Organizer", "organizer2@campus.test", Roles.Organizer);
        var s1 = await CreateUser(users, "Student One", "student1@campus.test", Roles.Student);
        var s2 = await CreateUser(users, "Student Two", "student2@campus.test", Roles.Student);
        var s3 = await CreateUser(users, "Student Three", "student3@campus.test", Roles.Student);

        var cats = new[] { "Workshop", "Competition", "Meetup", "Seminar", "Sports" }.Select(n => new Category { Name = n }).ToList();
        db.Categories.AddRange(cats);
        await db.SaveChangesAsync();
        int Cat(string n) => cats.First(c => c.Name == n).Id;

        var now = DateTime.Now;
        Event Ev(string title, string venue, string cat, int startDays, int cap, EventStatus st, string org, string desc = "Sample event description.") =>
            new()
            {
                Title = title, Description = desc, Venue = venue, CategoryId = Cat(cat),
                StartDate = now.Date.AddDays(startDays).AddHours(10), EndDate = now.Date.AddDays(startDays).AddHours(13),
                Capacity = cap, Status = st, OrganizerId = org
            };

        var upcoming1 = Ev("ASP.NET Core MVC Workshop", "Lab 3, CS Building", "Workshop", 5, 30, EventStatus.Published, org1.Id, "Hands-on intro to MVC, EF Core and Identity.");
        var upcoming2 = Ev("Campus Hackathon", "Main Hall", "Competition", 12, 100, EventStatus.Published, org1.Id, "24-hour team coding competition.");
        var full = Ev("Career Talk: Working Abroad", "Auditorium B", "Seminar", 8, 2, EventStatus.Published, org2.Id, "Small session - already full.");
        var ended = Ev("Welcome Meetup (ended)", "Cafeteria", "Meetup", -10, 50, EventStatus.Published, org2.Id);
        var cancelled = Ev("Football Friendly (cancelled)", "Sports Field", "Sports", 6, 22, EventStatus.Cancelled, org2.Id);
        var pending = Ev("AI Seminar (pending approval)", "Room 201", "Seminar", 15, 60, EventStatus.Pending, org1.Id);
        var draft = Ev("Photography Walk (draft)", "Campus Garden", "Meetup", 20, 25, EventStatus.Draft, org2.Id);
        db.Events.AddRange(upcoming1, upcoming2, full, ended, cancelled, pending, draft);
        await db.SaveChangesAsync();

        db.Registrations.AddRange(
            new EventRegistration { EventId = full.Id, StudentId = s1.Id, RegisteredAt = now.AddDays(-2) },
            new EventRegistration { EventId = full.Id, StudentId = s2.Id, RegisteredAt = now.AddDays(-1) },
            new EventRegistration { EventId = upcoming1.Id, StudentId = s1.Id, RegisteredAt = now.AddHours(-5) },
            new EventRegistration { EventId = upcoming1.Id, StudentId = s3.Id, RegisteredAt = now.AddHours(-3), Status = RegistrationStatus.Cancelled, CancelledAt = now.AddHours(-1) });
        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> CreateUser(UserManager<ApplicationUser> um, string name, string email, string role)
    {
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = name, IsActive = true };
        var res = await um.CreateAsync(u, DemoPassword);
        if (!res.Succeeded) throw new InvalidOperationException(string.Join("; ", res.Errors.Select(e => e.Description)));
        await um.AddToRoleAsync(u, role);
        return u;
    }
}
