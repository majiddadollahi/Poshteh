using System.Globalization;
using System.Security.Claims;

namespace Poshteh.Identities.Api.Authorization;

internal static class IdentitiesClaims
{
    /// <summary>Reads the numeric user id from the configured claim; <see langword="null"/> when absent or not a positive number.</summary>
    public static long? GetUserId(ClaimsPrincipal? principal, string claimType)
    {
        var value = principal?.FindFirst(claimType)?.Value;
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }
}
