namespace FactoryPulse.Web.Services;

/// <summary>
/// Per-circuit login state (scoped in Blazor Server = one browser session).
/// Holds the JWT returned by POST /api/auth/login; the API client attaches it
/// to write requests. Read endpoints stay anonymous by design.
/// </summary>
public sealed class AuthState
{
    public string? Token { get; private set; }
    public string? Username { get; private set; }
    public string? Role { get; private set; }

    public bool IsAuthenticated => Token is not null;

    public void Login(string token, string username, string role)
    {
        Token = token;
        Username = username;
        Role = role;
    }

    public void Logout()
    {
        Token = null;
        Username = null;
        Role = null;
    }
}
