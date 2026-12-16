using System.ComponentModel.DataAnnotations;

namespace Project_NhaHangvaDatBan.Models
{
    // ViewModel dùng để hiển thị và xác thực dữ liệu khi người dùng xem/cập nhật thông tin tài khoản
    public class AccountProfileViewModel
    {
        // Họ và tên người dùng (bắt buộc nhập, tối đa 120 ký tự)
        [Required(ErrorMessage = "Bạn hãy nhập họ tên.")]
        [StringLength(120)]
        public string HoTen { get; set; }

        // Địa chỉ email người dùng (bắt buộc nhập, kiểm tra định dạng email, tối đa 254 ký tự)
        [Required(ErrorMessage = "Bạn hãy nhập email.")]
        [EmailAddress(ErrorMessage = "Email chưa đúng định dạng.")]
        [StringLength(254)]
        public string Email { get; set; }

        // Số điện thoại liên hệ (tùy chọn, tối đa 20 ký tự)
        [StringLength(20)]
        public string SoDienThoai { get; set; }
    }
}