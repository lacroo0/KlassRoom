using KlassRoom.Services;
using KlassRoom.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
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

builder.Services.AddHostedService<ReservationStoreInitializationService>();
builder.Services.AddHostedService<ReservationExpirationService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();
