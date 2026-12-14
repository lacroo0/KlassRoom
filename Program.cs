using KlassRoom.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<GoogleSheetsReservationStore>();
builder.Services.AddSingleton<IReservationStore>(serviceProvider =>
    serviceProvider.GetRequiredService<GoogleSheetsReservationStore>());
builder.Services.AddHostedService<GoogleSheetsInitializationService>();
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
