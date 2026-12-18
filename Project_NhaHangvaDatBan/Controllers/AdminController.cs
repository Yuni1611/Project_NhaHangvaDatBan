using Project_NhaHangvaDatBan.Filters;
using Project_NhaHangvaDatBan.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Web.Mvc;

namespace Project_NhaHangvaDatBan.Controllers
{
    // Model dữ liệu dùng riêng cho trang quản trị Admin
    // Dữ liệu nhà hàng mà trang quản trị dùng để hiển thị và chỉnh sửa.
    public class RestaurantManageItem
    {
        public int MaNhaHang { get; set; }
        public string TenNhaHang { get; set; }
        public string DiaChi { get; set; }
        public int TrangThai { get; set; }
    }

    // Gom danh sách đặt bàn, nhà hàng và bộ lọc cho màn hình Admin.
    public class AdminDashboardViewModel
    {
        public List<BookingHistoryItem> Bookings { get; set; } = new List<BookingHistoryItem>();
        public List<RestaurantManageItem> Restaurants { get; set; } = new List<RestaurantManageItem>();
        public string FilterStatus { get; set; }
    }

    // Controller quản trị dành riêng cho tài khoản có vai trò Admin
    [AdminAuthorize]
    // Controller dành cho Admin xem đơn đặt bàn và quản lý trạng thái nhà hàng.
    public class AdminController : Controller
    {
        // Lấy chuỗi kết nối SQL Server của hệ thống FoodTable từ Web.config
        private string GetFoodTableConnectionString()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["FoodTableDB"];
            return settings != null ? settings.ConnectionString : null;
        }

        // Trang tổng quan Admin: hiển thị đơn đặt bàn từ khách hàng và danh sách nhà hàng để chỉnh sửa
        [HttpGet]
        public ActionResult Index(string trangThai = "")
        {
            string connectionString = GetFoodTableConnectionString();
            var model = new AdminDashboardViewModel
            {
                FilterStatus = (trangThai ?? "").Trim()
            };

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["AdminError"] = "Chưa cấu hình chuỗi kết nối FoodTableDB.";
                return View(model);
            }

            const string sqlBookings = @"
SELECT
    db.MaDatBan,
    COALESCE(n.TenNhaHang, N'Nhà hàng') AS TenNhaHang,
    db.NgayGioDatBan,
    db.SoLuongKhach,
    db.SoDienThoaiLienHe,
    db.YeuCauDacBiet,
    db.TrangThai
FROM dbo.DatBan AS db
LEFT JOIN dbo.NhaHang AS n
    ON n.MaNhaHang = db.MaNhaHang
WHERE (@TrangThai = N'' OR db.TrangThai = @TrangThai)
ORDER BY db.ThoiDiemTao DESC;";

            const string sqlRestaurants = @"
SELECT
    MaNhaHang,
    TenNhaHang,
    DiaChi,
    TrangThai
FROM dbo.NhaHang
ORDER BY MaNhaHang ASC;";

            try
            {
                using (var connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    using (var cmdBookings = new SqlCommand(sqlBookings, connection))
                    {
                        cmdBookings.Parameters.Add("@TrangThai", SqlDbType.NVarChar, 50).Value = model.FilterStatus;

                        using (var reader = cmdBookings.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                model.Bookings.Add(new BookingHistoryItem
                                {
                                    MaDatBan = Convert.ToInt32(reader["MaDatBan"]),
                                    TenNhaHang = Convert.ToString(reader["TenNhaHang"]),
                                    NgayGioDatBan = Convert.ToDateTime(reader["NgayGioDatBan"]),
                                    SoLuongKhach = Convert.ToInt32(reader["SoLuongKhach"]),
                                    SoDienThoaiLienHe = reader["SoDienThoaiLienHe"] == DBNull.Value
                                        ? ""
                                        : Convert.ToString(reader["SoDienThoaiLienHe"]),
                                    YeuCauDacBiet = reader["YeuCauDacBiet"] == DBNull.Value
                                        ? ""
                                        : Convert.ToString(reader["YeuCauDacBiet"]),
                                    TrangThai = Convert.ToString(reader["TrangThai"])
                                });
                            }
                        }
                    }

                    using (var cmdRestaurants = new SqlCommand(sqlRestaurants, connection))
                    using (var reader = cmdRestaurants.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            model.Restaurants.Add(new RestaurantManageItem
                            {
                                MaNhaHang = Convert.ToInt32(reader["MaNhaHang"]),
                                TenNhaHang = reader["TenNhaHang"] == DBNull.Value ? "" : Convert.ToString(reader["TenNhaHang"]),
                                DiaChi = reader["DiaChi"] == DBNull.Value ? "" : Convert.ToString(reader["DiaChi"]),
                                TrangThai = reader["TrangThai"] == DBNull.Value ? 0 : Convert.ToInt32(reader["TrangThai"])
                            });
                        }
                    }
                }
            }
            catch (SqlException)
            {
                TempData["AdminError"] = "Không thể tải dữ liệu quản trị từ cơ sở dữ liệu.";
            }

            return View(model);
        }

        // Xác nhận hoặc đổi trạng thái đơn đặt bàn của khách hàng + lưu tin nhắn cho khách trên web
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cập nhật trạng thái đặt bàn và lưu phản hồi của Admin xuống SQL Server.
        public ActionResult CapNhatTrangThaiDatBan(int maDatBan, string trangThaiMoi, string loiNhanAdmin = "")
        {
            var allowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Chờ xác nhận",
                "Đã tiếp nhận",
                "Đã đến",
                "Đã hủy"
            };

            trangThaiMoi = (trangThaiMoi ?? "").Trim();
            loiNhanAdmin = (loiNhanAdmin ?? "").Trim();

            if (maDatBan <= 0 || !allowedStatuses.Contains(trangThaiMoi))
            {
                TempData["AdminError"] = "Trạng thái đơn đặt bàn không hợp lệ.";
                return RedirectToAction("Index");
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["AdminError"] = "Chưa cấu hình chuỗi kết nối FoodTableDB.";
                return RedirectToAction("Index");
            }

            string maDonHienThi = "FT" + maDatBan.ToString("D6");
            string tinNhanAdmin = BuildCustomerMessage(maDonHienThi, trangThaiMoi, loiNhanAdmin);

            const string sqlUpdate = @"
UPDATE dbo.DatBan
SET TrangThai = @TrangThai,
    TinNhanAdmin = @TinNhanAdmin,
    ThoiGianTinNhan = SYSUTCDATETIME()
WHERE MaDatBan = @MaDatBan;";

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(sqlUpdate, connection))
                {
                    command.Parameters.Add("@TrangThai", SqlDbType.NVarChar, 50).Value = trangThaiMoi;
                    command.Parameters.Add("@TinNhanAdmin", SqlDbType.NVarChar, 500).Value =
                        string.IsNullOrWhiteSpace(tinNhanAdmin) ? (object)DBNull.Value : tinNhanAdmin;
                    command.Parameters.Add("@MaDatBan", SqlDbType.Int).Value = maDatBan;

                    connection.Open();
                    int affected = command.ExecuteNonQuery();

                    if (affected > 0)
                    {
                        TempData["AdminSuccess"] = "Đã cập nhật đơn " + maDonHienThi +
                            " sang trạng thái \"" + trangThaiMoi + "\" và gửi tin nhắn tới khách hàng.";
                    }
                    else
                    {
                        TempData["AdminError"] = "Không tìm thấy đơn đặt bàn " + maDonHienThi + ".";
                    }
                }
            }
            catch (SqlException ex)
            {
                TempData["AdminError"] = "Lỗi khi cập nhật trạng thái đơn đặt bàn: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // Hàm phụ trợ dựng nội dung tin nhắn hiển thị cho khách trên web
        private static string BuildCustomerMessage(string maDonHienThi, string trangThaiMoi, string loiNhanAdmin)
        {
            string baseMessage;

            if (string.Equals(trangThaiMoi, "Đã tiếp nhận", StringComparison.OrdinalIgnoreCase))
            {
                baseMessage = "Nhà hàng đã xác nhận đơn đặt bàn " + maDonHienThi + " của bạn. Hẹn gặp bạn đúng giờ!";
            }
            else if (string.Equals(trangThaiMoi, "Đã đến", StringComparison.OrdinalIgnoreCase))
            {
                baseMessage = "Cảm ơn bạn đã đến nhà hàng cho đơn " + maDonHienThi + ". Chúc bạn dùng bữa ngon miệng!";
            }
            else if (string.Equals(trangThaiMoi, "Đã hủy", StringComparison.OrdinalIgnoreCase))
            {
                baseMessage = "Đơn đặt bàn " + maDonHienThi + " đã bị hủy. Vui lòng liên hệ nhà hàng nếu cần hỗ trợ thêm.";
            }
            else
            {
                baseMessage = "Đơn đặt bàn " + maDonHienThi + " hiện đang ở trạng thái \"" + trangThaiMoi + "\".";
            }

            if (!string.IsNullOrWhiteSpace(loiNhanAdmin))
            {
                baseMessage += " Ghi chú từ nhà hàng: " + loiNhanAdmin;
            }

            // Giới hạn tối đa 500 ký tự khớp độ dài cột NVARCHAR(500) trong SQL Server
            return baseMessage.Length > 500 ? baseMessage.Substring(0, 500) : baseMessage;
        }

        // Cập nhật tên, địa chỉ và trạng thái (Đang mở = 1 / Tạm ẩn = 0) của nhà hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu tên, địa chỉ hoặc trạng thái hoạt động của nhà hàng vào database.
        public ActionResult SuaNhaHang(int? id, int? maNhaHang, string tenNhaHang, string diaChi, int? trangThai)
        {
            int restaurantId = id ?? maNhaHang ?? 0;
            tenNhaHang = (tenNhaHang ?? "").Trim();
            diaChi = (diaChi ?? "").Trim();
            int statusValue = (trangThai.HasValue && trangThai.Value == 1) ? 1 : 0;

            if (restaurantId <= 0 || string.IsNullOrWhiteSpace(tenNhaHang))
            {
                TempData["AdminError"] = "Thông tin nhà hàng cập nhật không hợp lệ.";
                return RedirectToAction("Index");
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["AdminError"] = "Chưa cấu hình chuỗi kết nối FoodTableDB.";
                return RedirectToAction("Index");
            }

            const string sqlUpdateRestaurant = @"
UPDATE dbo.NhaHang
SET TenNhaHang = @TenNhaHang,
    DiaChi = @DiaChi,
    TrangThai = @TrangThai
WHERE MaNhaHang = @MaNhaHang;";

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(sqlUpdateRestaurant, connection))
                {
                    command.Parameters.Add("@TenNhaHang", SqlDbType.NVarChar, 200).Value = tenNhaHang;
                    command.Parameters.Add("@DiaChi", SqlDbType.NVarChar, 300).Value = diaChi;
                    command.Parameters.Add("@TrangThai", SqlDbType.Int).Value = statusValue;
                    command.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = restaurantId;

                    connection.Open();
                    int affected = command.ExecuteNonQuery();

                    if (affected > 0)
                    {
                        TempData["AdminSuccess"] = "Đã cập nhật nhà hàng #" + restaurantId +
                            " (" + (statusValue == 1 ? "Đang mở" : "Tạm ẩn") + ").";
                    }
                    else
                    {
                        TempData["AdminError"] = "Không tìm thấy nhà hàng #" + restaurantId + ".";
                    }
                }
            }
            catch (SqlException ex)
            {
                TempData["AdminError"] = "Lỗi khi cập nhật nhà hàng: " + ex.Message;
            }

            return RedirectToAction("Index");
        }
    }
}