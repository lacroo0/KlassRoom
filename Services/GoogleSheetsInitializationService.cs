namespace KlassRoom.Services;

public sealed class GoogleSheetsInitializationService : IHostedService
{
    private readonly IReservationStore _reservationStore;

    public GoogleSheetsInitializationService(IReservationStore reservationStore)
    {
        _reservationStore = reservationStore;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        return _reservationStore.InitializeAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
