using System;

namespace Project_NhaHangvaDatBan.Models
{
    // Model đại diện cho một dòng lịch sử đặt bàn của người dùng
    public class BookingHistoryItem
    {
        // Mã định danh phiếu đặt bàn trong cơ sở dữ liệu
        public int MaDatBan { get; set; }

        // Tên nhà hàng được đặt bàn
        public string TenNhaHang { get; set; }

        // Ngày và giờ khách dự kiến đến dùng bữa
        public DateTime NgayGioDatBan { get; set; }

        // Tổng số lượng khách đi cùng
        public int SoLuongKhach { get; set; }

        // Số điện thoại liên hệ khi đặt bàn
        public string SoDienThoaiLienHe { get; set; }

        // Ghi chú hoặc yêu cầu đặc biệt của khách (nếu có)
        public string YeuCauDacBiet { get; set; }

        // Trạng thái hiện tại của đơn đặt bàn (ví dụ: Chờ xác nhận, Đã tiếp nhận, Đã hủy)
        public string TrangThai { get; set; }

        // Tin nhắn phản hồi từ Admin khi xác nhận / cập nhật đơn đặt bàn
        public string TinNhanAdmin { get; set; }

        // Thời điểm Admin gửi tin nhắn phản hồi
        public DateTime? ThoiGianTinNhan { get; set; }
    }
}