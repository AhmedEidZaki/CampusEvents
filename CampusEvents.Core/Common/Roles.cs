namespace CampusEvents.Core.Common;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Organizer = "Organizer";
    public const string Student = "Student";
    public static readonly string[] All = { Admin, Organizer, Student };
}
