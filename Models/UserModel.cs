using System.ComponentModel.DataAnnotations;

namespace KlassRoom.Models
{
    public class UserModel
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(255)]
        public string MicrosoftId { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string Program { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string Section { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<ReservationModel> Reservations { get; set; }
            = new List<ReservationModel>();
    }
}
