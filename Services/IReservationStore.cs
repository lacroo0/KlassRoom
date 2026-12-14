using KlassRoom.Models;

namespace KlassRoom.Services;

public enum ReservationCreateStatus
{
    Created,
    RoomNotFound,
    RoomAlreadyReserved
}

public sealed record ReservationCreateResult(
    ReservationCreateStatus Status,
    ReservationResponse? Reservation);

public interface IReservationStore
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ReservationResponse>> GetActiveReservationsAsync(
        DateTime localNow,
        CancellationToken cancellationToken);

    Task<ReservationCreateResult> CreateReservationAsync(
        CreateReservationRequest request,
        DateTime localNow,
        CancellationToken cancellationToken);

    Task<bool> DeleteReservationAsync(Guid id, CancellationToken cancellationToken);

    Task<int> DeleteExpiredReservationsAsync(DateTime localNow, CancellationToken cancellationToken);
}
