using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Mvc;

namespace Project_NhaHangvaDatBan.Controllers
{
    public class RestaurantDbInfo
    {
        public int MaNhaHang { get; set; }
        public string TenNhaHang { get; set; }
        public string DiaChi { get; set; }
        public int TrangThai { get; set; }
    }

    // Controller điều hướng trang chủ, danh sách nhà hàng và xử lý đặt bàn
    public class HomeController : Controller
    {
        private const string GuestLastBookingSessionKey = "GuestLastBookingUtc";
        private const string GuestStatusPendingVerify = "Chờ xác thực SĐT";
        private const string MemberStatusPending = "Chờ xác nhận";

        // Mở trang danh sách toàn bộ nhà hàng
        public ActionResult DanhSachNhaHang()
        {
            return View();
        }

        // Mở trang chủ khám phá nhà hàng và đặt bàn
        public ActionResult Index()
        {
            var hiddenRestaurants = new List<string>();
            var dbRestaurants = new Dictionary<int, RestaurantDbInfo>();

            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["FoodTableDB"];
            if (settings != null && !string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                try
                {
                    using (var connection = new SqlConnection(settings.ConnectionString))
                    {
                        connection.Open();
                        using (var cmd = new SqlCommand(
                            "SELECT MaNhaHang, LTRIM(RTRIM(TenNhaHang)), ISNULL(DiaChi, N''), ISNULL(TrangThai, 1) FROM dbo.NhaHang;",
                            connection))
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int id = reader[0] != DBNull.Value ? Convert.ToInt32(reader[0]) : 0;
                                string name = reader[1] != DBNull.Value ? Convert.ToString(reader[1]).Trim() : "";
                                string address = reader[2] != DBNull.Value ? Convert.ToString(reader[2]).Trim() : "";
                                int status = reader[3] != DBNull.Value ? Convert.ToInt32(reader[3]) : 1;

                                if (id > 0)
                                {
                                    dbRestaurants[id] = new RestaurantDbInfo
                                    {
                                        MaNhaHang = id,
                                        TenNhaHang = name,
                                        DiaChi = address,
                                        TrangThai = status
                                    };
                                }

                                if (status == 0 && !string.IsNullOrWhiteSpace(name))
                                {
                                    hiddenRestaurants.Add(name);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Trace.TraceWarning("Load restaurants failed: {0}", ex.Message);
                }
            }

            ViewBag.HiddenRestaurants = hiddenRestaurants;
            ViewBag.DbRestaurants = dbRestaurants;
            return View();
        }

        // Cho phép đặt bàn cả khi chưa có tài khoản; tăng cường kiểm tra thông tin và bảo mật cho khách vãng lai
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult SaveBooking(
            string restaurantName,
            string bookingDate,
            string bookingTime,
            int? guestCount,
            string bookingName,
            string bookingPhone,
            string specialRequest,
            string websiteTrap)
        {
            // 1. Chống bot tự động điền trường bẫy ẩn (honeypot)
            if (!string.IsNullOrWhiteSpace(websiteTrap))
            {
                return BookingError("Yêu cầu không hợp lệ.", 400);
            }

            int loggedInUserId;
            bool isLoggedIn = int.TryParse(Convert.ToString(Session["UserID"]), out loggedInUserId) && loggedInUserId > 0;

            // 2. Giới hạn tần suất gửi yêu cầu đối với khách chưa có tài khoản (tối thiểu 60 giây/lần)
            if (!isLoggedIn)
            {
                if (Session[GuestLastBookingSessionKey] is DateTime)
                {
                    DateTime lastUtc = (DateTime)Session[GuestLastBookingSessionKey];
                    double secondsElapsed = (DateTime.UtcNow - lastUtc).TotalSeconds;
                    if (secondsElapsed < 60)
                    {
                        int waitSeconds = Math.Max(1, (int)Math.Ceiling(60 - secondsElapsed));
                        return BookingError("Bạn vừa gửi yêu cầu đặt bàn. Vui lòng đợi " + waitSeconds + " giây trước khi đặt tiếp.", 429);
                    }
                }
            }

            // 3. Chuẩn hóa dữ liệu đầu vào
            restaurantName = (restaurantName ?? "").Trim();
            bookingName = Regex.Replace((bookingName ?? "").Trim(), @"\s+", " ");
            bookingPhone = (bookingPhone ?? "").Trim();
            specialRequest = (specialRequest ?? "").Trim();

            if (restaurantName.Length == 0)
            {
                return BookingError("Bạn hãy chọn nhà hàng.", 400);
            }

            // Kiểm tra họ tên chặt chẽ hơn khi đặt bàn không có tài khoản
            int minNameLength = isLoggedIn ? 1 : 2;
            if (bookingName.Length < minNameLength || bookingName.Length > 120)
            {
                return BookingError(isLoggedIn
                    ? "Tên cần có từ 1 đến 120 ký tự."
                    : "Vui lòng nhập đầy đủ họ tên người đặt (từ 2 đến 120 ký tự).", 400);
            }

            if (!isLoggedIn && !Regex.IsMatch(bookingName, @"^[\p{L}\s.'-]+$"))
            {
                return BookingError("Họ tên khách đặt bàn không được chứa chữ số hoặc ký tự đặc biệt.", 400);
            }

            // Kiểm tra số điện thoại 10 số bắt đầu bằng 0 và chặn các dãy số ảo/lặp lại
            if (!Regex.IsMatch(bookingPhone, @"^0[0-9]{9}$"))
            {
                return BookingError("Số điện thoại cần có 10 chữ số và bắt đầu bằng số 0.", 400);
            }

            if (!isLoggedIn && IsSuspiciousPhoneNumber(bookingPhone))
            {
                return BookingError("Số điện thoại có dấu hiệu không hợp lệ. Vui lòng nhập số điện thoại liên hệ thực tế.", 400);
            }

            // Kiểm tra số lượng khách (khách chưa có tài khoản giới hạn tối đa 10 khách/đơn)
            int maxGuests = isLoggedIn ? 30 : 10;
            if (!guestCount.HasValue || guestCount.Value < 1 || guestCount.Value > maxGuests)
            {
                return BookingError(isLoggedIn
                    ? "Số lượng khách cần từ 1 đến 30."
                    : "Đặt bàn không tài khoản chỉ hỗ trợ tối đa 10 khách/lần. Vui lòng đăng nhập hoặc liên hệ trực tiếp nếu đi nhóm đông hơn.", 400);
            }

            if (specialRequest.Length > 1000)
            {
                return BookingError("Yêu cầu đặc biệt không được dài quá 1.000 ký tự.", 400);
            }

            // 4. Kiểm tra định dạng ngày giờ, khung giờ mở cửa (10:00-22:00, bước 30 phút) và khoảng thời gian
            DateTime bookingDateTime;
            if (!DateTime.TryParseExact(
                    (bookingDate ?? "") + " " + (bookingTime ?? ""),
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out bookingDateTime))
            {
                return BookingError("Bạn hãy chọn ngày và giờ đặt bàn hợp lệ.", 400);
            }

            TimeSpan selectedTime;
            if (!TimeSpan.TryParseExact(bookingTime, @"hh\:mm", CultureInfo.InvariantCulture, out selectedTime) ||
                selectedTime < new TimeSpan(10, 0, 0) ||
                selectedTime > new TimeSpan(22, 0, 0) ||
                selectedTime.Minutes % 30 != 0)
            {
                return BookingError("Giờ đặt cần trong khoảng 10:00–22:00 và theo mốc 30 phút.", 400);
            }

            DateTime now = DateTime.Now;
            DateTime minAllowedTime = isLoggedIn ? now : now.AddMinutes(30);
            DateTime maxAllowedTime = now.AddDays(60);

            if (bookingDateTime < minAllowedTime)
            {
                return BookingError(isLoggedIn
                    ? "Thời gian đặt bàn phải từ hiện tại trở đi."
                    : "Đặt bàn không tài khoản cần đặt trước ít nhất 30 phút so với hiện tại.", 400);
            }

            if (bookingDateTime > maxAllowedTime)
            {
                return BookingError("Chỉ hỗ trợ đặt bàn trước tối đa 60 ngày.", 400);
            }

            // 5. Đọc chuỗi kết nối SQL Server và lưu đơn đặt bàn
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["FoodTableDB"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                return BookingError("Website chưa được cấu hình kết nối SQL Server.", 500);
            }

            string initialStatus = isLoggedIn ? MemberStatusPending : GuestStatusPendingVerify;
            string guestNote = isLoggedIn
                ? specialRequest
                : ("[Khách chưa đăng nhập] " + specialRequest).Trim();

            try
            {
                using (SqlConnection connection = new SqlConnection(settings.ConnectionString))
                {
                    connection.Open();

                    int? maNhaHang = FindActiveRestaurantId(connection, restaurantName);
                    if (!maNhaHang.HasValue)
                    {
                        return BookingError("Không tìm thấy nhà hàng đang hoạt động trong cơ sở dữ liệu.", 400);
                    }

                    // Với khách chưa đăng nhập, kiểm tra tránh đặt trùng nhiều đơn quanh cùng khung giờ
                    if (!isLoggedIn && HasRecentDuplicateGuestBooking(connection, maNhaHang.Value, bookingPhone, bookingDateTime))
                    {
                        return BookingError("Số điện thoại này đã có đơn đặt bàn gần khung giờ đã chọn. Vui lòng kiểm tra lại hoặc liên hệ nhà hàng.", 409);
                    }

                    using (SqlCommand command = connection.CreateCommand())
                    {
                        // Lưu MaNguoiDung = NULL khi khách chưa có tài khoản (yêu cầu cột MaNguoiDung cho phép NULL)
                        command.CommandText = @"
INSERT INTO dbo.DatBan
    (MaNguoiDung, MaNhaHang, TenNguoiDat, NgayGioDatBan, SoLuongKhach,
     SoDienThoaiLienHe, YeuCauDacBiet, TrangThai)
OUTPUT INSERTED.MaDatBan
VALUES
    (@MaNguoiDung, @MaNhaHang, @TenNguoiDat, @NgayGioDatBan, @SoLuongKhach,
     @SoDienThoaiLienHe, NULLIF(@YeuCauDacBiet, N''), @TrangThai);";

                        command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value =
                            isLoggedIn ? (object)loggedInUserId : DBNull.Value;
                        command.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = maNhaHang.Value;
                        command.Parameters.Add("@TenNguoiDat", SqlDbType.NVarChar, 120).Value = bookingName;
                        command.Parameters.Add("@NgayGioDatBan", SqlDbType.DateTime2).Value = bookingDateTime;
                        command.Parameters.Add("@SoLuongKhach", SqlDbType.Int).Value = guestCount.Value;
                        command.Parameters.Add("@SoDienThoaiLienHe", SqlDbType.NVarChar, 20).Value = bookingPhone;
                        command.Parameters.Add("@YeuCauDacBiet", SqlDbType.NVarChar, 1000).Value =
                            guestNote.Length == 0 ? (object)DBNull.Value : guestNote;
                        command.Parameters.Add("@TrangThai", SqlDbType.NVarChar, 50).Value = initialStatus;

                        object savedId = command.ExecuteScalar();
                        if (savedId == null || savedId == DBNull.Value)
                        {
                            return BookingError("Không lưu được yêu cầu đặt bàn.", 500);
                        }

                        if (!isLoggedIn)
                        {
                            Session[GuestLastBookingSessionKey] = DateTime.UtcNow;
                        }

                        int bookingId = Convert.ToInt32(savedId);
                        return Json(new
                        {
                            success = true,
                            isGuestBooking = !isLoggedIn,
                            code = "FT" + bookingId.ToString("D6"),
                            status = initialStatus,
                            message = isLoggedIn
                                ? "Yêu cầu đặt bàn đã được lưu và đang chờ nhà hàng xác nhận."
                                : "Đơn đặt bàn (khách chưa đăng nhập) đã được ghi nhận ở trạng thái \"Chờ xác thực SĐT\". Nhà hàng sẽ kiểm tra thông tin và liên hệ xác nhận với bạn."
                        });
                    }
                }
            }
            catch (SqlException sqlEx)
            {
                Trace.TraceError("SaveBooking SQL error: {0}", sqlEx);
                if (sqlEx.Number == 515)
                {
                    return BookingError("Cột MaNguoiDung trong bảng DatBan đang bắt buộc NOT NULL. Hãy cho phép NULL ở cột MaNguoiDung trong SQL Server.", 500);
                }
                return BookingError("Lỗi SQL (" + sqlEx.Number + "): " + sqlEx.Message, 500);
            }
            catch (Exception exception)
            {
                Trace.TraceError("SaveBooking failed: {0}", exception);
                return BookingError("Lỗi hệ thống: " + exception.Message, 500);
            }
        }

        private static int? FindActiveRestaurantId(SqlConnection connection, string restaurantName)
        {
            using (var cmd = new SqlCommand(
                "SELECT TOP 1 MaNhaHang FROM dbo.NhaHang WHERE LTRIM(RTRIM(TenNhaHang)) = @TenNhaHang AND TrangThai = 1;",
                connection))
            {
                cmd.Parameters.Add("@TenNhaHang", SqlDbType.NVarChar, 160).Value = restaurantName;
                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                {
                    return Convert.ToInt32(result);
                }
            }
            return null;
        }

        private static bool HasRecentDuplicateGuestBooking(
            SqlConnection connection,
            int maNhaHang,
            string phone,
            DateTime bookingDateTime)
        {
            const string sql = @"
SELECT COUNT(1)
FROM dbo.DatBan
WHERE MaNhaHang = @MaNhaHang
  AND SoDienThoaiLienHe = @SoDienThoaiLienHe
  AND TrangThai <> N'Đã hủy'
  AND ABS(DATEDIFF(MINUTE, NgayGioDatBan, @NgayGioDatBan)) <= 120;";

            using (var cmd = new SqlCommand(sql, connection))
            {
                cmd.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = maNhaHang;
                cmd.Parameters.Add("@SoDienThoaiLienHe", SqlDbType.NVarChar, 20).Value = phone;
                cmd.Parameters.Add("@NgayGioDatBan", SqlDbType.DateTime2).Value = bookingDateTime;
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        private static bool IsSuspiciousPhoneNumber(string phone)
        {
            if (string.IsNullOrEmpty(phone) || phone.Length != 10)
            {
                return true;
            }

            // Toàn bộ 10 chữ số giống nhau (VD: 0000000000, 0999999999)
            if (new string(phone[0], 10) == phone)
            {
                return true;
            }

            // Các dãy số mẫu/ảo phổ biến
            string[] blockedPhones =
            {
                "0123456789",
                "0987654321",
                "0111111111",
                "0222222222",
                "0333333333",
                "0444444444",
                "0555555555",
                "0666666666",
                "0777777777",
                "0888888888"
            };

            for (int i = 0; i < blockedPhones.Length; i++)
            {
                if (phone == blockedPhones[i])
                {
                    return true;
                }
            }

            return false;
        }

        // Trả về phản hồi lỗi JSON kèm mã HTTP trạng thái tương ứng
        private JsonResult BookingError(string message, int statusCode)
        {
            Response.StatusCode = statusCode;
            Response.TrySkipIisCustomErrors = true;
            return Json(new { success = false, message = message });
        }

        // Mở trang giới thiệu
        public ActionResult About()
        {
            ViewBag.Message = "Your application description page.";
            return View();
        }

        // Mở trang liên hệ
        public ActionResult Contact()
        {
            ViewBag.Message = "Your contact page.";
            return View();
        }
    }
}