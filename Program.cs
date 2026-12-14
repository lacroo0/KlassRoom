using KlassRoom.Data;
using KlassRoom.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHostedService<ReservationExpirationService>();

var connectionString = builder.Configuration.GetConnectionString("KlassRoomConnection")
    ?? throw new InvalidOperationException("The 'KlassRoomConnection' connection string is missing.");

builder.Services.AddDbContext<KlassRoomDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.Parse("10.11.0-mariadb")));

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
