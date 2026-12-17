namespace FitCycle.Api;

public static class HttpContextExtensions
{
    /// <summary>
    /// Real client IP behind Railway's proxy. Uses the LAST X-Forwarded-For entry (the one
    /// the edge proxy appended) — earlier entries are client-supplied and spoofable.
    /// </summary>
    public static string? ClientIp(this HttpContext ctx)
    {
        var xff = ctx.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(xff))
        {
            var last = xff.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
            if (!string.IsNullOrEmpty(last)) return last;
        }
        return ctx.Connection.RemoteIpAddress?.ToString();
    }

    /// <summary>429 with Retry-After and a human message (shown as-is on the login screen).</summary>
    public static IResult TooManyAttempts(this HttpContext ctx, TimeSpan wait)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes));
        ctx.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
        return Results.Json(new { error = $"Demasiados intentos fallidos. Vuelve a intentarlo en {minutes} min." }, statusCode: 429);
    }
}
