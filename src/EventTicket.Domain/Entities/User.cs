using EventTicket.Domain.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class User : BaseEntity
{
    public required string Name { get; set; }

    /// <summary>
    /// Stored lower-cased using the invariant culture and constrained unique in the database.
    /// Never fold this with the current culture: on a Turkish machine "I".ToLower() is "ı".
    /// </summary>
    public required string Email { get; set; }

    public required string PasswordHash { get; set; }

    public UserRole Role { get; set; } = UserRole.Participant;

    public DateTimeOffset CreatedDate { get; set; }

    // Null until the profile is completed - ProfileRules.IsComplete is what reads these four
    // as a set rather than one at a time. See ADR-0104.
    public DateOnly? DateOfBirth { get; set; }

    public Gender? Gender { get; set; }

    public Nationality? Nationality { get; set; }

    /// <summary>
    /// A national ID or passport number. Never returned in full - see
    /// <see cref="EventTicket.Domain.Enums.AttendeeField.IdNumber"/> for why only the last
    /// four digits ever leave this row.
    /// </summary>
    public string? NationalIdNumber { get; set; }

    public ICollection<Event> OrganizedEvents { get; set; } = [];
    public ICollection<Ticket> Tickets { get; set; } = [];
    public ICollection<Feedback> Feedbacks { get; set; } = [];
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}
