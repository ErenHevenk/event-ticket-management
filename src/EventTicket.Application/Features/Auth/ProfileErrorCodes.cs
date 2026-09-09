namespace EventTicket.Application.Features.Auth;

/// <summary>
/// Stable reasons a profile save is refused - the same shape as <c>TicketErrorCodes</c> and
/// <c>CheckInErrorCodes</c>, but reached differently: these ride on FluentValidation failures
/// rather than on a thrown exception, so they arrive in the <c>errorCodes</c> extension of a
/// 400 rather than as a single <c>errorCode</c> on the problem itself.
///
/// They exist so a translated screen can say *which* field is wrong and *why* without printing
/// the validator's own English message (#158). FluentValidation is pinned to the invariant
/// culture (ADR-0012), so those messages are English on every screen in all six languages -
/// they are for a developer reading a response, and the code is what a client maps.
/// </summary>
public static class ProfileErrorCodes
{
    public const string DateOfBirthImplausible = "PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE";
    public const string NationalityRequiredForIdentityNumber = "PROFILE_NATIONALITY_REQUIRED_FOR_ID_NUMBER";
    public const string TurkishIdentityNumberFormat = "PROFILE_TURKISH_IDENTITY_NUMBER_FORMAT";
    public const string PassportNumberFormat = "PROFILE_PASSPORT_NUMBER_FORMAT";
}
