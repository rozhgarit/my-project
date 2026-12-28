using StrikeBowling.Database;
using StrikeBowling.Models;

var builder = WebApplication.CreateBuilder(args);

// Support platforms (Render, Railway, Cloud Run, etc.) that inject PORT.
var hasExplicitUrls = args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase))
    || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));
var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!hasExplicitUrls && int.TryParse(portEnv, out var port) && port is > 0 and <= 65535)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

var configuredDbPath = builder.Configuration["BOWLING_DB_PATH"];
var dbPath = string.IsNullOrWhiteSpace(configuredDbPath)
    ? Path.Combine(builder.Environment.ContentRootPath, "data", "bowling.db")
    : Path.GetFullPath(configuredDbPath, builder.Environment.ContentRootPath);
builder.Logging.AddConsole();
builder.Services.AddHealthChecks();
builder.Services.AddCors(options =>
{
    // Lets a local editor preview (for example Live Server) use the local API.
    // Production requests still use the same origin and need no CORS permission.
    options.AddPolicy("LocalPreview", policy => policy
        .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("127.0.0.1", StringComparison.Ordinal)))
        .AllowAnyHeader()
        .AllowAnyMethod());
});
var seedSampleBookings = bool.TryParse(builder.Configuration["SEED_SAMPLE_BOOKINGS"], out var configuredSeedSampleBookings)
    ? configuredSeedSampleBookings
    : builder.Environment.IsDevelopment();
builder.Services.AddSingleton(_ => new BowlingRepository(dbPath, seedSampleBookings));

var app = builder.Build();

// Ensure database file is created & seeded on startup
_ = app.Services.GetRequiredService<BowlingRepository>();

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache";
    }
});
app.UseCors("LocalPreview");
app.MapHealthChecks("/health");

// Helper for admin header validation
static bool IsAdmin(HttpContext ctx, BowlingRepository repo)
{
    var token = ctx.Request.Headers["X-Admin-Token"].FirstOrDefault();
    return repo.ValidateAdminToken(token);
}

var api = app.MapGroup("/api");

// Public settings & lanes
api.MapGet("/settings", (BowlingRepository repo) => Results.Ok(repo.GetSettings()));

api.MapGet("/lanes", (BowlingRepository repo) => Results.Ok(repo.GetLanes()));

api.MapGet("/availability", (string? date, string? startTime, BowlingRepository repo) =>
{
    var targetDate = string.IsNullOrWhiteSpace(date) ? DateTime.Now.ToString("yyyy-MM-dd") : date;
    try
    {
        return Results.Ok(repo.GetAvailability(targetDate, startTime));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

// Public booking creation
api.MapPost("/bookings", (CreateBookingRequest req, BowlingRepository repo) =>
{
    try
    {
        var booking = repo.CreateBooking(req);
        return Results.Created($"/api/bookings/lookup?q={booking.BookingCode}", booking);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { error = ex.Message });
    }
});

// Public booking lookup by code or phone
api.MapGet("/bookings/lookup", (string? q, BowlingRepository repo) =>
{
    if (string.IsNullOrWhiteSpace(q))
        return Results.BadRequest(new { error = "QUERY_REQUIRED" });
    return Results.Ok(repo.LookupBookings(q));
});

// Public cancel by booking code
api.MapPost("/bookings/{code}/cancel", (string code, BowlingRepository repo) =>
{
    try
    {
        var cancelled = repo.CancelByCode(code);
        return cancelled is null
            ? Results.NotFound(new { error = "BOOKING_NOT_FOUND" })
            : Results.Ok(cancelled);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { error = ex.Message });
    }
});

// Admin authentication
api.MapPost("/admin/login", (AdminLoginRequest req, BowlingRepository repo) =>
{
    var token = repo.VerifyAdminPinAndCreateToken(req.Pin ?? "");
    if (token is null)
        return Results.Unauthorized();
    return Results.Ok(new AdminLoginResponse(true, token, "OK"));
});

// Admin endpoints
api.MapGet("/admin/stats", (string? date, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    return Results.Ok(repo.GetDashboardStats(date));
});

api.MapGet("/admin/bookings", (string? date, string? status, string? search, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    return Results.Ok(repo.GetAllBookings(date, status, search));
});

api.MapPatch("/admin/bookings/{id:int}/status", (int id, UpdateBookingStatusRequest req, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    try
    {
        var updated = repo.UpdateBookingStatus(id, req.Status);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

api.MapDelete("/admin/bookings/{id:int}", (int id, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    return repo.DeleteBooking(id) ? Results.NoContent() : Results.NotFound();
});

api.MapPut("/admin/lanes/{id:int}", (int id, UpdateLaneRequest req, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    try
    {
        var updated = repo.UpdateLane(id, req);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

api.MapPut("/admin/settings", (UpdateSettingsRequest req, HttpContext ctx, BowlingRepository repo) =>
{
    if (!IsAdmin(ctx, repo)) return Results.Unauthorized();
    try
    {
        return Results.Ok(repo.UpdateSettings(req));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

api.MapGet("/health", () => Results.Ok(new { status = "ok", db = "sqlite" }));

// Redirect /admin/ to /admin so relative asset paths in admin.html always resolve
app.Use(async (ctx, next) =>
{
    if (string.Equals(ctx.Request.Path.Value, "/admin/", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/admin" + ctx.Request.QueryString.Value, permanent: false);
        return;
    }
    await next();
});

// Serve dedicated Admin Dashboard page
app.MapGet("/admin", (HttpContext ctx, IWebHostEnvironment env) =>
{
    ctx.Response.Headers.CacheControl = "no-cache";
    return Results.File(Path.Combine(env.WebRootPath, "admin.html"), "text/html; charset=utf-8");
});

app.MapFallbackToFile("index.html");

app.Run();
