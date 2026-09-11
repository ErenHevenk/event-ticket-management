using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using EventTicket.API.Common;
using EventTicket.Application;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Security;
using EventTicket.Infrastructure;
using EventTicket.Infrastructure.Auth;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Infrastructure.Persistence.Seed;
using EventTicket.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------
// Layers. Application registers the MediatR pipeline and its validators; Infrastructure
// registers everything that touches the outside world.
// ---------------------------------------------------------------------------------------
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Enums travel as their names. "Completed" survives a reordering of the enum;
        // the number 4 does not, and it is unreadable in a network tab besides.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// ---------------------------------------------------------------------------------------
// Errors. Every exception becomes a ProblemDetails response through one handler.
// ---------------------------------------------------------------------------------------
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------------------------------------------------------------------------------------
// Authentication. This side only validates tokens; issuing them belongs to the
// authentication feature. The claim names both sides agree on live in JwtClaimNames.
// ---------------------------------------------------------------------------------------
var jwtSection = builder.Configuration.GetSection("Jwt");
var signingKey = ResolveSigningKey(jwtSection["Key"], builder.Environment.IsDevelopment());

// The authentication feature issues tokens with this exact key - see JwtSigningKey.
builder.Services.AddSingleton(new JwtSigningKey(signingKey));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Without this the handler rewrites "sub" and "role" into long WS-* URIs, and the
        // claim names the token was built with stop matching the ones the code reads.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"] ?? "EventTicket",
            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"] ?? "EventTicket.Client",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKey),
            ValidateLifetime = true,
            // The default five-minute grace period is generous for an event-day check-in.
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtClaimNames.Name,
            RoleClaimType = JwtClaimNames.Role
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // A browser cannot attach an Authorization header to a WebSocket handshake,
                // so SignalR passes the token in the query string instead. Accept it only
                // for the hub paths.
                var accessToken = context.Request.Query["access_token"];

                if (!string.IsNullOrEmpty(accessToken)
                    && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// ---------------------------------------------------------------------------------------
// The Angular dev server. AllowCredentials is required for the SignalR connection, and it
// rules out AllowAnyOrigin, so the origins are listed explicitly.
// ---------------------------------------------------------------------------------------
const string AngularCorsPolicy = "AngularDevServer";
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:4200"];

builder.Services.AddCors(options => options.AddPolicy(AngularCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()
    // Content-Disposition isn't one of the handful of response headers a browser exposes to
    // script by default - without this, the attendee export's filename is invisible to the
    // frontend even though it's right there in the network tab.
    .WithExposedHeaders("Content-Disposition")));

builder.Services.AddSignalR();

// ---------------------------------------------------------------------------------------
// Forgot-password is otherwise free: an unauthenticated endpoint that writes a row and
// sends mail for any address typed at it. Partitioned per client IP rather than one global
// bucket, so one abusive caller cannot exhaust everybody else's requests along with their
// own. See ADR-0103.
//
// The purchase-adjacent endpoints below extend the same pattern - see ADR-0312. Login and
// register have no token yet, so they are partitioned per IP like forgot-password. Cart,
// checkout, event registration and waitlist run behind [Authorize] and UseRateLimiter()
// below runs after UseAuthentication()/UseAuthorization(), so the caller's JWT "sub" claim
// is already on HttpContext.User by the time the partition key is read - each signed-in
// caller gets their own bucket instead of sharing one keyed by IP, which would over-throttle
// everyone behind the same NAT or office network.
// ---------------------------------------------------------------------------------------
static string PartitionByCaller(HttpContext context) =>
    context.User.FindFirst(JwtClaimNames.Subject)?.Value
        ?? context.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";

// Bound from configuration, not fixed here, so appsettings.Development.json can turn a
// window up for a machine where several seeded accounts sign in from the same IP in quick
// succession - see RateLimiterLimits's own doc comment.
var rateLimits = builder.Configuration.GetSection(RateLimiterLimits.SectionName).Get<RateLimiterLimits>()
    ?? new RateLimiterLimits();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(RateLimiterPolicies.ForgotPassword, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(15),
                PermitLimit = 3,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.AuthLogin, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.AuthLogin.WindowMinutes),
                PermitLimit = rateLimits.AuthLogin.PermitLimit,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.AuthRegister, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.AuthRegister.WindowMinutes),
                PermitLimit = rateLimits.AuthRegister.PermitLimit,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.Cart, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: PartitionByCaller(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.Cart.WindowMinutes),
                PermitLimit = rateLimits.Cart.PermitLimit,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.Checkout, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: PartitionByCaller(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.Checkout.WindowMinutes),
                PermitLimit = rateLimits.Checkout.PermitLimit,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.EventRegistration, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: PartitionByCaller(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.EventRegistration.WindowMinutes),
                PermitLimit = rateLimits.EventRegistration.PermitLimit,
                QueueLimit = 0,
            }));

    options.AddPolicy(RateLimiterPolicies.Waitlist, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: PartitionByCaller(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(rateLimits.Waitlist.WindowMinutes),
                PermitLimit = rateLimits.Waitlist.PermitLimit,
                QueueLimit = 0,
            }));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Event and Ticket Management API",
        Version = "v1",
        Description = "Events, venues, tickets, check-in, feedback and the assist endpoints."
    });

    // Lets the Swagger page carry a bearer token, so protected endpoints are testable
    // without a separate HTTP client.
    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the access token only. Swagger adds the Bearer prefix itself."
    });

    // OpenAPI.NET v2 points a requirement at a definition by id rather than embedding a
    // second copy of the scheme object, and the reference needs the document it resolves in.
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = []
    });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "v1"));

    await InitialiseDatabaseAsync(app);
}

app.UseCors(AngularCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHub<EventHub>("/hubs/events");

app.Run();

// ---------------------------------------------------------------------------------------

/// <summary>
/// Applies pending migrations and seeds the development data. Only ever called outside
/// Production - a real deployment applies migrations as its own deliberate step rather than
/// racing several instances to do it at startup.
/// </summary>
static async Task InitialiseDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();

        await DatabaseSeeder.SeedAsync(
            context,
            services.GetRequiredService<IPasswordHasher>(),
            services.GetRequiredService<IDateTimeProvider>(),
            logger);
    }
    catch (Exception exception)
    {
        // Starting without a database is a worse outcome than starting with a loud log
        // line, so this does not take the process down: the developer sees the reason and
        // fixes docker compose rather than reading a stack trace on a dead process.
        logger.LogError(exception, "Could not migrate or seed the database.");
    }
}

/// <summary>
/// Reads the token signing key from configuration. In development a missing key is replaced
/// with a random one so a fresh clone runs immediately; tokens then stop working across a
/// restart, which is the intended nudge to set a real key in user-secrets. Outside
/// development a missing key stops startup rather than silently accepting a weak default.
/// </summary>
static byte[] ResolveSigningKey(string? configuredKey, bool isDevelopment)
{
    if (!string.IsNullOrWhiteSpace(configuredKey))
    {
        return Encoding.UTF8.GetBytes(configuredKey);
    }

    if (!isDevelopment)
    {
        throw new InvalidOperationException(
            "Jwt:Key is not configured. Provide it through the environment before starting.");
    }

    return RandomNumberGenerator.GetBytes(64);
}
