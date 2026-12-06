namespace Emissions.Application.Auth;

/// <summary>Why an authentication operation failed. The API maps each code to an HTTP status.</summary>
public enum AuthError
{
    /// <summary>
    /// Wrong e-mail or password, or the account is temporarily locked after failed logins.
    /// One error for all three cases, so the login response does not reveal which e-mails are registered.
    /// </summary>
    InvalidCredentials,

    /// <summary>A user with this e-mail already exists.</summary>
    EmailTaken,

    /// <summary>The password does not meet the password policy; see <see cref="AuthResult{T}.Details"/>.</summary>
    WeakPassword,

    /// <summary>The refresh token is unknown, expired, revoked or already used.</summary>
    InvalidRefreshToken,
}

/// <summary>Either a value or an error, without exceptions for expected failures.</summary>
public sealed record AuthResult<T>(T? Value, AuthError? Error, IReadOnlyList<string> Details)
{
    public bool Succeeded => Error is null;
}

/// <summary>Factory methods: AuthResult.Success(value), AuthResult.Failure&lt;T&gt;(error).</summary>
public static class AuthResult
{
    public static AuthResult<T> Success<T>(T value) => new(value, null, []);

    public static AuthResult<T> Failure<T>(AuthError error, IReadOnlyList<string>? details = null) =>
        new(default, error, details ?? []);
}
