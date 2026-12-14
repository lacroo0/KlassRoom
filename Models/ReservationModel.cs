using System.ComponentModel.DataAnnotations;

namespace KlassRoom.Models
{
    public class ReservationModel
    {
        [Key]
        public int Id { get; set; }

        public int RoomId { get; set; }
        public RoomModel Room { get; set; } = null!;

        public int? UserId { get; set; }
        public UserModel? User { get; set; }

        [Required]
        [MaxLength(50)]
        public string ProgramAndSection { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Professor { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Subject { get; set; } = string.Empty;

        public DateTime ReservationDate { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public string Status { get; set; } = "Reserved";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}