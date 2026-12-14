using KlassRoom.Models;
using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Data
{
    public class KlassRoomDbContext : DbContext
    {
        public KlassRoomDbContext(DbContextOptions<KlassRoomDbContext> options)
            : base(options)
        {
        }

        public DbSet<UserModel> Users => Set<UserModel>();
        public DbSet<RoomModel> Rooms => Set<RoomModel>();
        public DbSet<ReservationModel> Reservations => Set<ReservationModel>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserModel>()
                .HasIndex(user => user.MicrosoftId)
                .IsUnique();

            modelBuilder.Entity<UserModel>()
                .HasIndex(user => user.Email)
                .IsUnique();

            modelBuilder.Entity<RoomModel>()
                .HasIndex(room => room.RoomCode)
                .IsUnique();

            modelBuilder.Entity<ReservationModel>()
                .HasIndex(reservation => new
                {
                    reservation.RoomId,
                    reservation.ReservationDate,
                    reservation.StartTime,
                    reservation.EndTime
                });

            modelBuilder.Entity<ReservationModel>()
                .HasOne(reservation => reservation.Room)
                .WithMany(room => room.Reservations)
                .HasForeignKey(reservation => reservation.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ReservationModel>()
                .HasOne(reservation => reservation.User)
                .WithMany(user => user.Reservations)
                .HasForeignKey(reservation => reservation.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<RoomModel>().HasData(
                new RoomModel { Id = 1, RoomCode = "S501", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 2, RoomCode = "S502", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 3, RoomCode = "S503", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 4, RoomCode = "S504", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 5, RoomCode = "S508", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 6, RoomCode = "S510", Location = "South Wing, 5th Floor", Floor = 5 },
                new RoomModel { Id = 7, RoomCode = "S511", Location = "South Wing, 5th Floor", Floor = 5 });
        }
    }
}
