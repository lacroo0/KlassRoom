using KlassRoom.Models;

namespace KlassRoom.Services;

public enum ReservationCreateStatus
{
    Created,
    RoomNotFound,
    RoomAlreadyReserved
}

public enum ReservationCancellationStatus
{
    Cancelled,
    NotFound,
    NotOwner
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

    Task<IReadOnlyList<ReservationResponse>> GetReservationHistoryAsync(
        DateTime localNow,
        CancellationToken cancellationToken);

    Task<ReservationCreateResult> CreateReservationAsync(
        CreateReservationRequest request,
        DateTime localNow,
        string ownerId,
        CancellationToken cancellationToken);

    Task<ReservationCancellationStatus> CancelReservationAsync(
        Guid id,
        string ownerId,
        CancellationToken cancellationToken);

    Task<int> ExpireReservationsAsync(DateTime localNow, CancellationToken cancellationToken);

    Task<int> ResetDailyReservationsAsync(CancellationToken cancellationToken);
}
