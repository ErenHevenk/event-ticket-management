using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;

namespace EventTicket.Application.Features.Auth.Dtos;

/// <param name="NationalIdNumberMasked">
/// The last four digits only, prefixed for display - never the number in full. See
/// <see cref="AttendeeField.IdNumber"/> for why.
/// </param>
public sealed record CurrentUserDto(
    Guid Id,
    string Name,
    string Email,
    UserRole Role,
    DateTimeOffset CreatedDate,
    DateOnly? DateOfBirth,
    Gender? Gender,
    Nationality? Nationality,
    string? NationalIdNumberMasked,
    bool IsProfileComplete,
    string? OrganizationName,
    string? Phone,
    bool IsApproved)
{
    /// <summary>
    /// The one place a <see cref="User"/> becomes a <see cref="CurrentUserDto"/>, so masking
    /// and the completeness check are computed once rather than copied into every handler
    /// that returns one of these.
    /// </summary>
    public static CurrentUserDto FromUser(User user) => new(
        user.Id,
        user.Name,
        user.Email,
        user.Role,
        user.CreatedDate,
        user.DateOfBirth,
        user.Gender,
        user.Nationality,
        MaskIdNumber(user.NationalIdNumber),
        ProfileRules.IsComplete(user),
        user.OrganizationName,
        user.Phone,
        user.IsApproved);

    private static string? MaskIdNumber(string? idNumber)
    {
        if (string.IsNullOrEmpty(idNumber))
        {
            return null;
        }

        var lastFour = idNumber.Length <= 4 ? idNumber : idNumber[^4..];
        return $"•••• {lastFour}";
    }
}
