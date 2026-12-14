using System.ComponentModel.DataAnnotations;

namespace KlassRoom.Models
{
    public class RoomModel
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(20)]
        public string RoomCode { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Location { get; set; } = "South Wing, 5th Floor";

        public int Floor { get; set; } = 5;

        public ICollection<ReservationModel> Reservations { get; set; }
            = new List<ReservationModel>();
    }
}