using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Data;

public sealed class KlassRoomDbContext : DbContext
{
    public KlassRoomDbContext(DbContextOptions<KlassRoomDbContext> options)
        : base(options)
    {
    }

    public DbSet<RoomEntity> Rooms => Set<RoomEntity>();

    public DbSet<ReservationEntity> Reservations => Set<ReservationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RoomEntity>(entity =>
        {
            entity.HasKey(room => room.RoomCode);
            entity.Property(room => room.RoomCode).HasMaxLength(20);
            entity.Property(room => room.Location).HasMaxLength(100).IsRequired();
            entity.Property(room => room.Floor).HasMaxLength(20).IsRequired();
            entity.HasData(
                new RoomEntity { RoomCode = "S501", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S502", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S503", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S504", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S508", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S510", Location = "South Wing, 5th Floor", Floor = "5" },
                new RoomEntity { RoomCode = "S511", Location = "South Wing, 5th Floor", Floor = "5" });
        });

        modelBuilder.Entity<ReservationEntity>(entity =>
        {
            entity.HasKey(reservation => reservation.Id);
            entity.Property(reservation => reservation.RoomCode).HasMaxLength(20).IsRequired();
            entity.Property(reservation => reservation.ProgramAndSection).HasMaxLength(50).IsRequired();
            entity.Property(reservation => reservation.Professor).HasMaxLength(100).IsRequired();
            entity.Property(reservation => reservation.Subject).HasMaxLength(150).IsRequired();
            entity.Property(reservation => reservation.Status).HasMaxLength(20).IsRequired();
            entity.Property(reservation => reservation.OwnerId).HasMaxLength(256);
            entity.Property(reservation => reservation.ReservationDate).HasColumnType("date");
            entity.Property(reservation => reservation.StartTime).HasColumnType("time");
            entity.Property(reservation => reservation.EndTime).HasColumnType("time");
            entity.Property(reservation => reservation.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(reservation => reservation.RoomCode)
                .IsUnique()
                .HasFilter("[Status] = N'reserved'");
            entity.HasOne<RoomEntity>()
                .WithMany()
                .HasForeignKey(reservation => reservation.RoomCode)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class RoomEntity
{
    public string RoomCode { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public string Floor { get; set; } = string.Empty;
}

public sealed class ReservationEntity
{
    public Guid Id { get; set; }

    public string RoomCode { get; set; } = string.Empty;

    public string ProgramAndSection { get; set; } = string.Empty;

    public string Professor { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public DateOnly ReservationDate { get; set; }

    public TimeSpan StartTime { get; set; }

    public TimeSpan EndTime { get; set; }

    public string Status { get; set; } = "reserved";

    public string? OwnerId { get; set; }

    public DateTime CreatedAt { get; set; }
}
