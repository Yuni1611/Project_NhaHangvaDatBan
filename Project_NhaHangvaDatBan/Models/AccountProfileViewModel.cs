using System.ComponentModel.DataAnnotations;

namespace Project_NhaHangvaDatBan.Models
{
    public class AccountProfileViewModel
    {
        [Required(ErrorMessage = "Bạn hãy nhập họ tên.")]
        [StringLength(120)]
        public string HoTen { get; set; }

        [Required(ErrorMessage = "Bạn hãy nhập email.")]
        [EmailAddress(ErrorMessage = "Email chưa đúng định dạng.")]
        [StringLength(254)]
        public string Email { get; set; }

        [StringLength(20)]
        public string SoDienThoai { get; set; }
    }
}