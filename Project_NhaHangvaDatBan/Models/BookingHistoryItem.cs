using System;

namespace Project_NhaHangvaDatBan.Models
{
    public class BookingHistoryItem
    {
        public int MaDatBan { get; set; }
        public string TenNhaHang { get; set; }
        public DateTime NgayGioDatBan { get; set; }
        public int SoLuongKhach { get; set; }
        public string SoDienThoaiLienHe { get; set; }
        public string YeuCauDacBiet { get; set; }
        public string TrangThai { get; set; }
    }
}