using KlassRoom.Hubs;
using KlassRoom.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IRoomReservationStore, RoomReservationStore>();
builder.Services.AddHostedService<DailyRoomResetService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
if (app.Environment.IsDevelopment())
{
    app.UseStaticFiles();
}
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapHub<RoomHub>("/hubs/rooms");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();
