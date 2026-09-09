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

    // All four are null until the participant fills them in, and stay nullable on purpose: an
    // account exists from sign-up, which asks for none of them.
    //
    // Only the first two decide whether the profile is complete - ProfileRules.IsComplete reads
    // DateOfBirth and Gender and nothing else. ADR-0022 narrowed it to that pair; ADR-0104's
    // original all-four reading refused registrations for events that never asked for the other
    // two, which ADR-0019 §5 says are collected per event rather than per account.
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
