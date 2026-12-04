namespace Sahyog.Api.Domain;

/// <summary>
/// A business rule was broken (e.g. "not enough quantity left").
/// The message is shown to the user, so write it in plain, friendly English.
/// Returned to the client as HTTP 400 (or 409 when <see cref="IsConflict"/> is true).
/// </summary>
public class BusinessRuleException(string message, bool isConflict = false) : Exception(message)
{
    public bool IsConflict { get; } = isConflict;
}

/// <summary>The thing asked for does not exist (or the user may not know it exists). HTTP 404.</summary>
public class NotFoundException(string message = "We could not find what you were looking for.") : Exception(message);

/// <summary>The user is logged in but not allowed to do this. HTTP 403.</summary>
public class ForbiddenException(string message = "You are not allowed to do this.") : Exception(message);
