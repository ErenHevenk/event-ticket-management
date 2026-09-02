using EventTicket.Domain.Enums;

namespace EventTicket.API.Common;

/// <summary>
/// The role names as they appear in the role claim. Taken from the enum with nameof, so
/// renaming a role breaks the build here instead of silently opening an endpoint.
/// </summary>
public static class Roles
{
    public const string Admin = nameof(UserRole.Admin);
    public const string Organizer = nameof(UserRole.Organizer);
    public const string Staff = nameof(UserRole.Staff);
    public const string Participant = nameof(UserRole.Participant);

    /// <summary>Whoever may run an event and read what people said about it.</summary>
    public const string OrganizerOrAdmin = $"{Organizer},{Admin}";

    /// <summary>Whoever may scan a ticket at the door.</summary>
    public const string StaffOrAdmin = $"{Staff},{Admin}";
}
