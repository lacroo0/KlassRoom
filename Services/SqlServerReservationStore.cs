using KlassRoom.Data;
using KlassRoom.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Services;

public sealed class SqlServerReservationStore : IReservationStore
{
    private static readonly (string RoomCode, string Location, string Floor)[] SeedRooms =
    [
        ("S501", "South Wing, 5th Floor", "5"),
        ("S502", "South Wing, 5th Floor", "5"),
        ("S503", "South Wing, 5th Floor", "5"),
        ("S504", "South Wing, 5th Floor", "5"),
        ("S508", "South Wing, 5th Floor", "5"),
        ("S510", "South Wing, 5th Floor", "5"),
        ("S511", "South Wing, 5th Floor", "5")
    ];

    private readonly IDbContextFactory<KlassRoomDbContext> _dbContextFactory;

    public SqlServerReservationStore(IDbContextFactory<KlassRoomDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            """
            IF COL_LENGTH(N'dbo.Reservations', N'OwnerId') IS NULL
                ALTER TABLE [dbo].[Reservations] ADD [OwnerId] nvarchar(256) NULL;

            IF EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE object_id = OBJECT_ID(N'[dbo].[Reservations]')
                    AND name = N'IX_Reservations_RoomCode'
                    AND (is_unique = 0 OR filter_definition IS NULL)
            )
                DROP INDEX [IX_Reservations_RoomCode] ON [dbo].[Reservations];

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE object_id = OBJECT_ID(N'[dbo].[Reservations]')
                    AND name = N'IX_Reservations_RoomCode'
            )
                CREATE UNIQUE INDEX [IX_Reservations_RoomCode]
                    ON [dbo].[Reservations] ([RoomCode])
                    WHERE [Status] = N'reserved';
            """,
            cancellationToken);

        if (!await db.Rooms.AnyAsync(cancellationToken))
        {
            db.Rooms.AddRange(SeedRooms.Select(room => new RoomEntity
            {
                RoomCode = room.RoomCode,
                Location = room.Location,
                Floor = room.Floor
            }));
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ReservationResponse>> GetActiveReservationsAsync(
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await ExpireReservationsAsync(db, localNow, cancellationToken);

        var reservations = await db.Reservations
            .AsNoTracking()
            .Where(reservation => reservation.Status == "reserved")
            .OrderBy(reservation => reservation.ReservationDate)
            .ThenBy(reservation => reservation.StartTime)
            .ToArrayAsync(cancellationToken);
        return reservations.Select(ToResponse).ToArray();
    }

    public async Task<IReadOnlyList<ReservationResponse>> GetReservationHistoryAsync(
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await ExpireReservationsAsync(db, localNow, cancellationToken);

        var reservations = await db.Reservations
            .AsNoTracking()
            .OrderByDescending(reservation => reservation.CreatedAt)
            .ThenByDescending(reservation => reservation.Id)
            .ToArrayAsync(cancellationToken);
        return reservations.Select(ToResponse).ToArray();
    }

    public async Task<ReservationCreateResult> CreateReservationAsync(
        CreateReservationRequest request,
        DateTime localNow,
        string ownerId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var roomCode = request.RoomCode.Trim().ToUpperInvariant();
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        await ExpireReservationsAsync(db, localNow, cancellationToken);

        if (!await db.Rooms.AnyAsync(room => room.RoomCode == roomCode, cancellationToken))
        {
            return new ReservationCreateResult(ReservationCreateStatus.RoomNotFound, null);
        }

        if (await db.Reservations.AnyAsync(
                reservation => reservation.RoomCode == roomCode
                    && reservation.Status == "reserved",
                cancellationToken))
        {
            return new ReservationCreateResult(ReservationCreateStatus.RoomAlreadyReserved, null);
        }

        var entity = new ReservationEntity
        {
            Id = Guid.NewGuid(),
            RoomCode = roomCode,
            ProgramAndSection = request.ProgramAndSection.Trim(),
            Professor = request.Professor.Trim(),
            Subject = request.Subject.Trim(),
            ReservationDate = request.ReservationDate,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = "reserved",
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow
        };
        db.Reservations.Add(entity);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            return new ReservationCreateResult(ReservationCreateStatus.RoomAlreadyReserved, null);
        }

        return new ReservationCreateResult(
            ReservationCreateStatus.Created,
            ToResponse(entity));
    }

    public async Task<ReservationCancellationStatus> CancelReservationAsync(
        Guid id,
        string ownerId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var reservation = await db.Reservations
            .SingleOrDefaultAsync(
                item => item.Id == id && item.Status == "reserved",
                cancellationToken);
        if (reservation is null)
        {
            return ReservationCancellationStatus.NotFound;
        }

        if (!string.Equals(reservation.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ReservationCancellationStatus.NotOwner;
        }

        reservation.Status = "cancelled";
        await db.SaveChangesAsync(cancellationToken);
        return ReservationCancellationStatus.Cancelled;
    }

    public async Task<int> ExpireReservationsAsync(
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await ExpireReservationsAsync(db, localNow, cancellationToken);
    }

    public async Task<int> ResetDailyReservationsAsync(CancellationToken cancellationToken)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Reservations
            .Where(reservation => reservation.Status == "reserved")
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(reservation => reservation.Status, "expired"),
                cancellationToken);
    }

    private static Task<int> ExpireReservationsAsync(
        KlassRoomDbContext db,
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(localNow);
        var currentTime = localNow.TimeOfDay;
        return db.Reservations
            .Where(reservation => reservation.Status == "reserved"
                && (
                reservation.ReservationDate < today
                || (reservation.ReservationDate == today && reservation.EndTime <= currentTime)))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(reservation => reservation.Status, "expired"),
                cancellationToken);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        return exception.InnerException is SqlException { Number: 2601 or 2627 };
    }

    private static ReservationResponse ToResponse(ReservationEntity reservation)
    {
        return new ReservationResponse(
            reservation.Id,
            reservation.RoomCode,
            reservation.ProgramAndSection,
            reservation.Professor,
            reservation.Subject,
            reservation.ReservationDate,
            reservation.StartTime,
            reservation.EndTime,
            reservation.Status,
            reservation.CreatedAt);
    }
}
