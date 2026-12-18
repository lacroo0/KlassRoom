using KlassRoom.Data;
using KlassRoom.Hubs;
using KlassRoom.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
var requireMicrosoftSignIn = builder.Configuration.GetValue<bool?>(
    "Authentication:RequireMicrosoftSignIn") ?? !builder.Environment.IsDevelopment();

builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = "KlassRoom.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api")
                || context.Request.Path.StartsWithSegments("/hubs"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api")
                || context.Request.Path.StartsWithSegments("/hubs"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });

var microsoftClientId = builder.Configuration["Authentication:Microsoft:ClientId"];
var microsoftClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"];
var microsoftTenantId = builder.Configuration["Authentication:Microsoft:TenantId"] ?? "common";
if (!string.IsNullOrWhiteSpace(microsoftClientId)
    && !string.IsNullOrWhiteSpace(microsoftClientSecret))
{
    builder.Services.AddAuthentication()
        .AddOpenIdConnect("Microsoft", options =>
        {
            options.Authority = $"https://login.microsoftonline.com/{microsoftTenantId}/v2.0";
            options.ClientId = microsoftClientId;
            options.ClientSecret = microsoftClientSecret;
            options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.CallbackPath = "/signin-oidc";
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.SaveTokens = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/Account/Login?error=microsoft");
                return Task.CompletedTask;
            };
        });
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("KlassRoomAccess", policy =>
    {
        if (requireMicrosoftSignIn)
        {
            policy.RequireAuthenticatedUser();
        }
        else
        {
            policy.RequireAssertion(_ => true);
        }
    });

    if (requireMicrosoftSignIn)
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();
    }
});

var databaseProvider = builder.Configuration["Database:Provider"] ?? "GoogleSheets";
switch (databaseProvider.Trim().ToLowerInvariant())
{
    case "googlesheets":
        builder.Services.AddSingleton<GoogleSheetsReservationStore>();
        builder.Services.AddSingleton<IReservationStore>(serviceProvider =>
            serviceProvider.GetRequiredService<GoogleSheetsReservationStore>());
        break;
    case "sqlserver":
        var connectionString = builder.Configuration.GetConnectionString("KlassRoom");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings:KlassRoom to a Microsoft SQL Server connection string.");
        }

        builder.Services.AddDbContextFactory<KlassRoomDbContext>(options =>
            options.UseSqlServer(connectionString));
        builder.Services.AddSingleton<SqlServerReservationStore>();
        builder.Services.AddSingleton<IReservationStore>(serviceProvider =>
            serviceProvider.GetRequiredService<SqlServerReservationStore>());
        break;
    default:
        throw new InvalidOperationException(
            $"Unsupported Database:Provider '{databaseProvider}'. Use 'GoogleSheets' or 'SqlServer'.");
}

builder.Services.AddHostedService<DailyRoomResetService>();
builder.Services.AddHostedService<ReservationStoreInitializationService>();
builder.Services.AddSingleton<RoomReservationBroadcaster>();
builder.Services.AddHostedService<ReservationExpirationService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapHub<RoomHub>("/hubs/rooms");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();
