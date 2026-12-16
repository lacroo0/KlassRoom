namespace KlassRoom.Services;

public sealed class ReservationStoreInitializationService : IHostedService
{
    private readonly IReservationStore _reservationStore;

    public ReservationStoreInitializationService(IReservationStore reservationStore)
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
