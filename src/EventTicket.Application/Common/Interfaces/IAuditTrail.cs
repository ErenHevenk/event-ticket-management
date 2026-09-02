namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// Where a handler records that something worth explaining later happened, without knowing
/// or caring how the record eventually reaches the database - that part is
/// <c>AuditLoggingBehavior</c>'s job, which persists whatever was recorded only if the
/// request completes without throwing. See ADR-0102.
/// </summary>
public interface IAuditTrail
{
    /// <summary>
    /// Records one entry for the current request. <paramref name="action"/> is short and
    /// past tense - "UserRegistered", not "register the user". <paramref name="actorUserId"/>
    /// defaults to whoever the request is signed in as; pass it explicitly only when the
    /// actor is not the signed-in caller, such as a brand-new account acting on itself
    /// during registration, before it has a token to be "signed in" with at all.
    /// </summary>
    void Record(string action, string entityName, Guid? entityId, Guid? actorUserId = null);
}
