namespace EventTicket.Domain.Enums;

public enum UserRole
{
    /// <summary>Manages system users and the shared lookup data.</summary>
    Admin = 1,

    /// <summary>Creates, publishes and monitors their own events.</summary>
    Organizer = 2,

    /// <summary>Validates QR codes and performs check-in on the event day.</summary>
    Staff = 3,

    /// <summary>Browses events, registers, holds tickets and leaves feedback.</summary>
    Participant = 4
}
