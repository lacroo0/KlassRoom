using System.ComponentModel.DataAnnotations;

namespace KlassRoom.Models
{
    public class CreateReservationRequest
    {
        [Required]
        [MaxLength(20)]
        public string RoomCode { get; set; } = string.Empty;

        public DateOnly ReservationDate { get; set; }

        [Required]
        [MaxLength(50)]
        public string ProgramAndSection { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Professor { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Subject { get; set; } = string.Empty;

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }
    }
}
