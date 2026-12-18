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
    // Dữ liệu món ăn lấy từ stored procedure dbo.usp_NhaHang_MonAn
    // Thông tin một món ăn đặc trưng được lấy từ database.
    public class RestaurantDishData
    {
        public string TenMon { get; set; }
        public decimal GiaThamKhao { get; set; }
        public string HinhAnh { get; set; }
    }

    // Dữ liệu nhà hàng lấy từ stored procedure dbo.usp_NhaHang_DanhSach
    // Dữ liệu đầy đủ của một nhà hàng dùng để dựng thẻ và cửa sổ chi tiết.
    public class RestaurantCardData
    {
        public int MaNhaHang { get; set; }
        public string TenNhaHang { get; set; }
        public string TenKhuVuc { get; set; }
        public string TenLoaiAmThuc { get; set; }
        public string DiaChi { get; set; }
        public string MoTa { get; set; }
        public string GioHoatDong { get; set; }
        public string PhuHopVoi { get; set; }
        public decimal GiaTrungBinh { get; set; }
        public decimal DiemDanhGia { get; set; }
        public int SoLuotDanhGia { get; set; }
        public string DuongDanAnh { get; set; }
        public bool NoiBat { get; set; }

        // Các món được dùng trong cửa sổ xem chi tiết nhà hàng
        public List<RestaurantDishData> MonAn { get; set; }
            = new List<RestaurantDishData>();
    }

    // Thông tin nhà hàng dùng ở trang chủ và danh sách chọn đặt bàn
    // Thông tin nhà hàng tối thiểu dùng trong danh sách chọn đặt bàn.
    public class RestaurantDbInfo
    {
        public int MaNhaHang { get; set; }
        public string TenNhaHang { get; set; }
        public string DiaChi { get; set; }
        public int TrangThai { get; set; }
        public string BookingLabel { get; set; }
    }

    // Controller điều hướng trang và gọi stored procedure trong SQL
    // Controller cung cấp trang chủ, danh sách nhà hàng và chức năng đặt bàn.
    public class HomeController : Controller
    {
        private const string GuestLastBookingSessionKey = "GuestLastBookingUtc";
        private const string GuestStatusPendingVerify = "Chờ xác thực SĐT";
        private const string MemberStatusPending = "Chờ xác nhận";

        // Mở trang danh sách nhà hàng, lấy nội dung từ stored procedure SQL
        public ActionResult DanhSachNhaHang()
        {
            return View(LoadRestaurantsFromSql());
        }

        // Mở trang chủ, lấy nội dung từ stored procedure SQL
        // Mở trang chủ và đưa dữ liệu nhà hàng từ SQL cho giao diện
        public ActionResult Index()
        {
            // Đọc nhà hàng và món ăn từ SQL
            List<RestaurantCardData> restaurants = LoadRestaurantsFromSql();

            // Chuẩn bị danh sách để Index.cshtml tra tên và địa chỉ theo mã
            var dbRestaurants = new Dictionary<int, RestaurantDbInfo>();
            var bookingRestaurants = new List<RestaurantDbInfo>();

            foreach (var restaurant in restaurants)
            {
                var restaurantInfo = new RestaurantDbInfo
                {
                    MaNhaHang = restaurant.MaNhaHang,
                    TenNhaHang = restaurant.TenNhaHang,
                    DiaChi = restaurant.DiaChi,
                    TrangThai = 1,
                    BookingLabel = string.IsNullOrWhiteSpace(restaurant.DiaChi)
                        ? restaurant.TenNhaHang
                        : restaurant.TenNhaHang + " — " + restaurant.DiaChi
                };

                dbRestaurants[restaurant.MaNhaHang] = restaurantInfo;
                bookingRestaurants.Add(restaurantInfo);
            }

            // Cung cấp dữ liệu cho các phần đang dùng ViewBag trong Index.cshtml
            ViewBag.DbRestaurants = dbRestaurants;
            ViewBag.BookingRestaurants = bookingRestaurants;
            ViewBag.HiddenRestaurants = new List<string>();

            return View(restaurants);
        }

        // Đọc danh sách nhà hàng và món ăn bằng stored procedure
        private List<RestaurantCardData> LoadRestaurantsFromSql()
        {
            var restaurants = new List<RestaurantCardData>();
            var restaurantsById = new Dictionary<int, RestaurantCardData>();

            ConnectionStringSettings settings =
                ConfigurationManager.ConnectionStrings["FoodTableDB"];

            if (settings == null ||
                string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                ViewBag.DatabaseLoadError =
                    "Không tìm thấy chuỗi kết nối FoodTableDB trong Web.config.";

                return restaurants;
            }

            try
            {
                using (var connection =
                       new SqlConnection(settings.ConnectionString))
                {
                    connection.Open();

                    // Gọi stored procedure lấy nhà hàng, ảnh, khu vực và đánh giá
                    using (var command = new SqlCommand(
                        "dbo.usp_NhaHang_DanhSach",
                        connection))
                    {
                        command.CommandType = CommandType.StoredProcedure;

                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int restaurantId =
                                    Convert.ToInt32(reader["MaNhaHang"]);

                                string openTime =
                                    Convert.ToString(reader["GioMoCua"]);

                                string closeTime =
                                    Convert.ToString(reader["GioDongCua"]);

                                string businessHours = "";

                                if (!string.IsNullOrWhiteSpace(openTime) &&
                                    !string.IsNullOrWhiteSpace(closeTime))
                                {
                                    businessHours =
                                        openTime + " - " + closeTime;
                                }
                                else if (!string.IsNullOrWhiteSpace(openTime))
                                {
                                    businessHours = openTime;
                                }
                                else if (!string.IsNullOrWhiteSpace(closeTime))
                                {
                                    businessHours = closeTime;
                                }

                                var restaurant = new RestaurantCardData
                                {
                                    MaNhaHang = restaurantId,
                                    TenNhaHang =
                                        Convert.ToString(reader["TenNhaHang"]),
                                    TenKhuVuc =
                                        Convert.ToString(reader["TenKhuVuc"]),
                                    TenLoaiAmThuc =
                                        Convert.ToString(reader["TenLoaiAmThuc"]),
                                    DiaChi =
                                        Convert.ToString(reader["DiaChi"]),
                                    MoTa =
                                        Convert.ToString(reader["MoTa"]),
                                    GioHoatDong = businessHours,
                                    PhuHopVoi =
                                        Convert.ToString(reader["PhuHopVoi"]),
                                    GiaTrungBinh =
                                        Convert.ToDecimal(reader["GiaTrungBinh"]),
                                    DiemDanhGia =
                                        Convert.ToDecimal(reader["DiemDanhGia"]),
                                    SoLuotDanhGia =
                                        Convert.ToInt32(reader["SoLuotDanhGia"]),
                                    DuongDanAnh =
                                        Convert.ToString(reader["DuongDanAnh"]),
                                    NoiBat =
                                        Convert.ToBoolean(reader["NoiBat"])
                                };

                                restaurants.Add(restaurant);
                                restaurantsById[restaurantId] = restaurant;
                            }
                        }
                    }

                    // Gọi stored procedure riêng lấy món ăn của các nhà hàng
                    using (var command = new SqlCommand(
                        "dbo.usp_NhaHang_MonAn",
                        connection))
                    {
                        command.CommandType = CommandType.StoredProcedure;

                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int restaurantId =
                                    Convert.ToInt32(reader["MaNhaHang"]);

                                // Chỉ gắn món vào nhà hàng có trong danh sách trả về
                                if (!restaurantsById.ContainsKey(restaurantId))
                                {
                                    continue;
                                }

                                restaurantsById[restaurantId].MonAn.Add(
                                    new RestaurantDishData
                                    {
                                        TenMon =
                                            Convert.ToString(reader["TenMon"]),
                                        GiaThamKhao =
                                            Convert.ToDecimal(reader["GiaThamKhao"]),
                                        HinhAnh =
                                            Convert.ToString(reader["HinhAnh"])
                                    });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Ghi lỗi chi tiết trong Output của Visual Studio
                Trace.TraceError(
                    "Load restaurants from stored procedures failed: {0}",
                    ex);

                // Hiển thị thông báo chung trên giao diện
                ViewBag.DatabaseLoadError =
                    "Không đọc được dữ liệu nhà hàng. Kiểm tra kết nối SQL Server và các stored procedure.";
            }

            return restaurants;
        }

        // Lưu yêu cầu đặt bàn bằng stored procedure dbo.usp_DatBan_Tao
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra dữ liệu đặt bàn và lưu yêu cầu mới vào SQL Server.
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
            // Chặn bot điền vào trường bẫy ẩn
            if (!string.IsNullOrWhiteSpace(websiteTrap))
            {
                return BookingError("Yêu cầu không hợp lệ.", 400);
            }

            int loggedInUserId;
            bool isLoggedIn =
                int.TryParse(
                    Convert.ToString(Session["UserID"]),
                    out loggedInUserId)
                && loggedInUserId > 0;

            // Giới hạn khách chưa đăng nhập gửi yêu cầu liên tục
            if (!isLoggedIn &&
                Session[GuestLastBookingSessionKey] is DateTime)
            {
                DateTime lastUtc =
                    (DateTime)Session[GuestLastBookingSessionKey];

                double secondsElapsed =
                    (DateTime.UtcNow - lastUtc).TotalSeconds;

                if (secondsElapsed < 60)
                {
                    int waitSeconds =
                        Math.Max(
                            1,
                            (int)Math.Ceiling(60 - secondsElapsed));

                    return BookingError(
                        "Bạn vừa gửi yêu cầu đặt bàn. Vui lòng đợi " +
                        waitSeconds +
                        " giây trước khi đặt tiếp.",
                        429);
                }
            }

            // Chuẩn hóa thông tin người dùng nhập
            restaurantName = (restaurantName ?? "").Trim();

            bookingName = Regex.Replace(
                (bookingName ?? "").Trim(),
                @"\s+",
                " ");

            bookingPhone = (bookingPhone ?? "").Trim();
            specialRequest = (specialRequest ?? "").Trim();

            if (restaurantName.Length == 0)
            {
                return BookingError("Bạn hãy chọn nhà hàng.", 400);
            }

            // Kiểm tra độ dài họ tên
            int minNameLength = isLoggedIn ? 1 : 2;

            if (bookingName.Length < minNameLength ||
                bookingName.Length > 120)
            {
                return BookingError(
                    isLoggedIn
                        ? "Tên cần có từ 1 đến 120 ký tự."
                        : "Vui lòng nhập đầy đủ họ tên người đặt (từ 2 đến 120 ký tự).",
                    400);
            }

            // Kiểm tra tên khách chưa đăng nhập
            if (!isLoggedIn &&
                !Regex.IsMatch(bookingName, @"^[\p{L}\s.'-]+$"))
            {
                return BookingError(
                    "Họ tên khách đặt bàn không được chứa chữ số hoặc ký tự đặc biệt.",
                    400);
            }

            // Kiểm tra số điện thoại gồm 10 chữ số, bắt đầu bằng số 0
            if (!Regex.IsMatch(bookingPhone, @"^0[0-9]{9}$"))
            {
                return BookingError(
                    "Số điện thoại cần có 10 chữ số và bắt đầu bằng số 0.",
                    400);
            }

            if (!isLoggedIn && IsSuspiciousPhoneNumber(bookingPhone))
            {
                return BookingError(
                    "Số điện thoại có dấu hiệu không hợp lệ. Vui lòng nhập số điện thoại liên hệ thực tế.",
                    400);
            }

            // Khách đăng nhập được đặt tối đa 30 người; khách khác tối đa 10
            int maxGuests = isLoggedIn ? 30 : 10;

            if (!guestCount.HasValue ||
                guestCount.Value < 1 ||
                guestCount.Value > maxGuests)
            {
                return BookingError(
                    isLoggedIn
                        ? "Số lượng khách cần từ 1 đến 30."
                        : "Đặt bàn không tài khoản chỉ hỗ trợ tối đa 10 khách/lần. Vui lòng đăng nhập hoặc liên hệ trực tiếp nếu đi nhóm đông hơn.",
                    400);
            }

            if (specialRequest.Length > 1000)
            {
                return BookingError(
                    "Yêu cầu đặc biệt không được dài quá 1.000 ký tự.",
                    400);
            }

            // Kiểm tra định dạng ngày giờ
            DateTime bookingDateTime;

            if (!DateTime.TryParseExact(
                    (bookingDate ?? "") + " " + (bookingTime ?? ""),
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out bookingDateTime))
            {
                return BookingError(
                    "Bạn hãy chọn ngày và giờ đặt bàn hợp lệ.",
                    400);
            }

            // Giờ đặt phải trong khoảng 10:00–22:00 theo mốc 30 phút
            TimeSpan selectedTime;

            if (!TimeSpan.TryParseExact(
                    bookingTime,
                    @"hh\:mm",
                    CultureInfo.InvariantCulture,
                    out selectedTime) ||
                selectedTime < new TimeSpan(10, 0, 0) ||
                selectedTime > new TimeSpan(22, 0, 0) ||
                selectedTime.Minutes % 30 != 0)
            {
                return BookingError(
                    "Giờ đặt cần trong khoảng 10:00–22:00 và theo mốc 30 phút.",
                    400);
            }

            // Đặt từ hiện tại trở đi và tối đa trước 60 ngày
            DateTime now = DateTime.Now;
            DateTime minAllowedTime =
                isLoggedIn ? now : now.AddMinutes(30);

            DateTime maxAllowedTime = now.AddDays(60);

            if (bookingDateTime < minAllowedTime)
            {
                return BookingError(
                    isLoggedIn
                        ? "Thời gian đặt bàn phải từ hiện tại trở đi."
                        : "Đặt bàn không tài khoản cần đặt trước ít nhất 30 phút so với hiện tại.",
                    400);
            }

            if (bookingDateTime > maxAllowedTime)
            {
                return BookingError(
                    "Chỉ hỗ trợ đặt bàn trước tối đa 60 ngày.",
                    400);
            }

            // Lấy chuỗi kết nối để gọi stored procedure lưu đơn
            ConnectionStringSettings settings =
                ConfigurationManager.ConnectionStrings["FoodTableDB"];

            if (settings == null ||
                string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                return BookingError(
                    "Website chưa được cấu hình kết nối SQL Server.",
                    500);
            }

            try
            {
                using (var connection =
                       new SqlConnection(settings.ConnectionString))
                using (var command = new SqlCommand(
                    "dbo.usp_DatBan_Tao",
                    connection))
                {
                    connection.Open();

                    // Báo cho ADO.NET biết đây là stored procedure
                    command.CommandType = CommandType.StoredProcedure;

                    command.Parameters.Add(
                        "@MaNguoiDung",
                        SqlDbType.Int).Value =
                        isLoggedIn
                            ? (object)loggedInUserId
                            : DBNull.Value;

                    command.Parameters.Add(
                        "@TenNhaHang",
                        SqlDbType.NVarChar,
                        160).Value = restaurantName;

                    command.Parameters.Add(
                        "@TenNguoiDat",
                        SqlDbType.NVarChar,
                        120).Value = bookingName;

                    command.Parameters.Add(
                        "@NgayGioDatBan",
                        SqlDbType.DateTime2).Value = bookingDateTime;

                    command.Parameters.Add(
                        "@SoLuongKhach",
                        SqlDbType.Int).Value = guestCount.Value;

                    command.Parameters.Add(
                        "@SoDienThoaiLienHe",
                        SqlDbType.NVarChar,
                        20).Value = bookingPhone;

                    command.Parameters.Add(
                        "@YeuCauDacBiet",
                        SqlDbType.NVarChar,
                        1000).Value =
                        string.IsNullOrWhiteSpace(specialRequest)
                            ? (object)DBNull.Value
                            : specialRequest;

                    // Nhận mã đơn đặt bàn do stored procedure trả về
                    SqlParameter bookingIdParameter =
                        command.Parameters.Add(
                            "@MaDatBan",
                            SqlDbType.Int);

                    bookingIdParameter.Direction =
                        ParameterDirection.Output;

                    // Nhận trạng thái được SQL xác định
                    SqlParameter statusParameter =
                        command.Parameters.Add(
                            "@TrangThai",
                            SqlDbType.NVarChar,
                            30);

                    statusParameter.Direction =
                        ParameterDirection.Output;

                    command.ExecuteNonQuery();

                    if (bookingIdParameter.Value == null ||
                        bookingIdParameter.Value == DBNull.Value)
                    {
                        return BookingError(
                            "Không lưu được yêu cầu đặt bàn.",
                            500);
                    }

                    int bookingId =
                        Convert.ToInt32(bookingIdParameter.Value);

                    string status =
                        Convert.ToString(statusParameter.Value);

                    if (!isLoggedIn)
                    {
                        Session[GuestLastBookingSessionKey] =
                            DateTime.UtcNow;
                    }

                    return Json(new
                    {
                        success = true,
                        isGuestBooking = !isLoggedIn,
                        code = "FT" + bookingId.ToString("D6"),
                        status = status,
                        message = isLoggedIn
                            ? "Yêu cầu đặt bàn đã được lưu và đang chờ nhà hàng xác nhận."
                            : "Đơn đặt bàn của bạn đã được ghi nhận. Nhà hàng sẽ kiểm tra thông tin và liên hệ xác nhận."
                    });
                }
            }
            catch (SqlException sqlEx)
            {
                Trace.TraceError(
                    "SaveBooking stored procedure error: {0}",
                    sqlEx);

                // Các mã lỗi này được ném từ dbo.usp_DatBan_Tao
                if (sqlEx.Number == 50001)
                {
                    return BookingError(
                        "Không tìm thấy nhà hàng đang hoạt động trong cơ sở dữ liệu.",
                        400);
                }

                if (sqlEx.Number == 50002)
                {
                    return BookingError(
                        "Số điện thoại này đã có đơn gần khung giờ đã chọn. Vui lòng kiểm tra lại hoặc liên hệ nhà hàng.",
                        409);
                }

                return BookingError(
                    "Lỗi SQL (" + sqlEx.Number + "): " + sqlEx.Message,
                    500);
            }
            catch (Exception ex)
            {
                Trace.TraceError(
                    "SaveBooking failed: {0}",
                    ex);

                return BookingError(
                    "Lỗi hệ thống: " + ex.Message,
                    500);
            }
        }

        // Chặn một số số điện thoại mẫu thường dùng để thử nghiệm
        private static bool IsSuspiciousPhoneNumber(string phone)
        {
            if (string.IsNullOrEmpty(phone) || phone.Length != 10)
            {
                return true;
            }

            // Chặn trường hợp cả 10 chữ số giống nhau
            if (new string(phone[0], 10) == phone)
            {
                return true;
            }

            // Chặn một số dãy điện thoại mẫu phổ biến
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

        // Trả lỗi JSON kèm mã trạng thái HTTP
        private JsonResult BookingError(string message, int statusCode)
        {
            Response.StatusCode = statusCode;
            Response.TrySkipIisCustomErrors = true;

            return Json(new
            {
                success = false,
                message = message
            });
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