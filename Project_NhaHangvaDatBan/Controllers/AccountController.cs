using Project_NhaHangvaDatBan.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Mvc;

namespace Project_NhaHangvaDatBan.Controllers
{
    // Controller quản lý tài khoản, đăng nhập/đăng ký, lịch sử đặt chỗ và danh sách nhà hàng yêu thích
    // Controller xử lý đăng nhập, đăng ký, hồ sơ, đặt chỗ và yêu thích của khách hàng.
    public class AccountController : Controller
    {
        // Lấy chuỗi kết nối SQL Server của hệ thống FoodTable từ Web.config
        private string GetFoodTableConnectionString()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["FoodTableDB"];
            return settings != null ? settings.ConnectionString : null;
        }

        // Đối chiếu mã hoặc tên nhà hàng để lấy MaNhaHang hợp lệ đang hoạt động trong database
        private int? ResolveMaNhaHang(SqlConnection connection, string id, string name)
        {
            id = (id ?? "").Trim();
            name = (name ?? "").Trim();

            int maNhaHang;
            if (int.TryParse(id, out maNhaHang) && maNhaHang > 0)
            {
                using (var cmdById = new SqlCommand(
                    "SELECT TOP 1 MaNhaHang FROM dbo.NhaHang WHERE MaNhaHang = @MaNhaHang AND TrangThai = 1;",
                    connection))
                {
                    cmdById.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = maNhaHang;
                    object result = cmdById.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                    {
                        return Convert.ToInt32(result);
                    }
                }
            }

            if (!string.IsNullOrEmpty(name))
            {
                using (var cmdByName = new SqlCommand(
                    "SELECT TOP 1 MaNhaHang FROM dbo.NhaHang WHERE TenNhaHang = @TenNhaHang AND TrangThai = 1;",
                    connection))
                {
                    cmdByName.Parameters.Add("@TenNhaHang", SqlDbType.NVarChar, 160).Value = name;
                    object result = cmdByName.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                    {
                        return Convert.ToInt32(result);
                    }
                }
            }

            return null;
        }

        // Lấy danh sách nhà hàng yêu thích của người dùng hiện tại từ database
        [HttpGet]
        public JsonResult GetFavorites()
        {
            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                return Json(new { success = false, items = new object[0] }, JsonRequestBehavior.AllowGet);
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return Json(new { success = false, items = new object[0], message = "Chưa cấu hình chuỗi kết nối FoodTableDB." }, JsonRequestBehavior.AllowGet);
            }

            var items = new List<FavoriteRestaurantItem>();

            const string sql = @"
SELECT
    yt.MaNhaHang,
    nh.TenNhaHang,
    nh.DiaChi,
    kv.TenKhuVuc,
    ha.DuongDanAnh
FROM dbo.YeuThich AS yt
INNER JOIN dbo.NhaHang AS nh
    ON nh.MaNhaHang = yt.MaNhaHang
LEFT JOIN dbo.KhuVuc AS kv
    ON kv.MaKhuVuc = nh.MaKhuVuc
OUTER APPLY (
    SELECT TOP 1 h.DuongDanAnh
    FROM dbo.HinhAnhNhaHang AS h
    WHERE h.MaNhaHang = nh.MaNhaHang
    ORDER BY h.LaAnhDaiDien DESC, h.ThuTuHienThi ASC, h.MaHinhAnh ASC
) AS ha
WHERE yt.MaNguoiDung = @MaNguoiDung
  AND nh.TrangThai = 1
ORDER BY yt.NgayLuu DESC;";

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                    connection.Open();

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int maNhaHang = reader.GetInt32(0);
                            string tenNhaHang = reader.IsDBNull(1) ? "" : reader.GetString(1);
                            string diaChi = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            string tenKhuVuc = reader.IsDBNull(3) ? "" : reader.GetString(3);
                            string rawImg = reader.IsDBNull(4) ? "" : reader.GetString(4);

                            string meta = string.IsNullOrWhiteSpace(tenKhuVuc)
                                ? diaChi
                                : (string.IsNullOrWhiteSpace(diaChi) ? tenKhuVuc : tenKhuVuc + " · " + diaChi);

                            string imageUrl = string.IsNullOrWhiteSpace(rawImg)
                                ? Url.Content("~/Content/Images/Restaurants/garden-bistro.jpg")
                                : (rawImg.StartsWith("~/") ? Url.Content(rawImg) : rawImg);

                            items.Add(new FavoriteRestaurantItem
                            {
                                Id = maNhaHang.ToString(),
                                Name = tenNhaHang,
                                Meta = meta,
                                Image = imageUrl
                            });
                        }
                    }
                }
            }
            catch (SqlException)
            {
                return Json(new { success = false, items = new object[0], message = "Không đọc được danh sách yêu thích từ database." }, JsonRequestBehavior.AllowGet);
            }

            Session["FavoriteRestaurants"] = items;
            return Json(new { success = true, items = items }, JsonRequestBehavior.AllowGet);
        }

        // Thêm hoặc xóa nhà hàng khỏi danh sách yêu thích của người dùng
        [HttpPost]
        public JsonResult ToggleFavorite(string id, string name, string meta, string image)
        {
            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                return Json(new { success = false, requireLogin = true });
            }

            id = (id ?? "").Trim();
            name = (name ?? "").Trim();
            if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(name))
            {
                return Json(new { success = false, message = "Thiếu mã hoặc tên nhà hàng." });
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return Json(new { success = false, message = "Chưa cấu hình chuỗi kết nối FoodTableDB." });
            }

            bool isSaved;
            int resolvedMaNhaHang;

            try
            {
                using (var connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    int? maybeMaNhaHang = ResolveMaNhaHang(connection, id, name);
                    if (!maybeMaNhaHang.HasValue)
                    {
                        return Json(new { success = false, message = "Không tìm thấy nhà hàng hợp lệ trong cơ sở dữ liệu." });
                    }
                    resolvedMaNhaHang = maybeMaNhaHang.Value;

                    int exists;
                    using (var cmdCheck = new SqlCommand(
                        "SELECT COUNT(1) FROM dbo.YeuThich WHERE MaNguoiDung = @MaNguoiDung AND MaNhaHang = @MaNhaHang;",
                        connection))
                    {
                        cmdCheck.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                        cmdCheck.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = resolvedMaNhaHang;
                        exists = Convert.ToInt32(cmdCheck.ExecuteScalar());
                    }

                    if (exists > 0)
                    {
                        using (var cmdDelete = new SqlCommand(
                            "DELETE FROM dbo.YeuThich WHERE MaNguoiDung = @MaNguoiDung AND MaNhaHang = @MaNhaHang;",
                            connection))
                        {
                            cmdDelete.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                            cmdDelete.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = resolvedMaNhaHang;
                            cmdDelete.ExecuteNonQuery();
                        }
                        isSaved = false;
                    }
                    else
                    {
                        using (var cmdInsert = new SqlCommand(
                            "INSERT INTO dbo.YeuThich (MaNguoiDung, MaNhaHang) VALUES (@MaNguoiDung, @MaNhaHang);",
                            connection))
                        {
                            cmdInsert.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                            cmdInsert.Parameters.Add("@MaNhaHang", SqlDbType.Int).Value = resolvedMaNhaHang;
                            cmdInsert.ExecuteNonQuery();
                        }
                        isSaved = true;
                    }
                }
            }
            catch (SqlException)
            {
                return Json(new { success = false, message = "Không cập nhật được trạng thái yêu thích vào database." });
            }

            return Json(new { success = true, isSaved = isSaved, id = resolvedMaNhaHang.ToString() });
        }

        // Xác thực đăng nhập bằng email hoặc số điện thoại, lưu quyền và điều hướng theo vai trò
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra thông tin đăng nhập với SQL Server và tạo phiên người dùng.
        public ActionResult DangNhap(string EmailOrPhone, string MatKhau, string returnUrl)
        {
            EmailOrPhone = (EmailOrPhone ?? "").Trim();
            MatKhau = MatKhau ?? "";

            if (EmailOrPhone.Length == 0 || MatKhau.Length == 0)
            {
                TempData["LoginError"] = "Hãy nhập email hoặc số điện thoại và mật khẩu.";
                TempData["OpenTab"] = "dangnhap";
                TempData["ReturnUrl"] = returnUrl;
                return RedirectToAction("Index", "Home");
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["LoginError"] = "Website chưa có cấu hình kết nối database.";
                TempData["OpenTab"] = "dangnhap";
                return RedirectToAction("Index", "Home");
            }

            int userId = 0;
            string hoTen = "";
            string soDienThoai = "";
            string passwordHash = null;
            string vaiTro = "User";

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                using (SqlCommand command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT MaNguoiDung, HoTen, SoDienThoai, MatKhauHash, VaiTro
FROM dbo.NguoiDung
WHERE (Email = @TaiKhoan OR SoDienThoai = @TaiKhoan)
  AND TrangThai = 1;";

                    command.Parameters.Add("@TaiKhoan", SqlDbType.NVarChar, 254).Value = EmailOrPhone;

                    connection.Open();

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            userId = reader.GetInt32(0);
                            hoTen = reader.GetString(1);
                            soDienThoai = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            passwordHash = reader.IsDBNull(3) ? null : reader.GetString(3);
                            vaiTro = reader.IsDBNull(4) ? "User" : reader.GetString(4).Trim();
                        }
                    }
                }
            }
            catch (SqlException)
            {
                TempData["LoginError"] = "Không kết nối được database. Hãy kiểm tra SQL Server.";
                TempData["OpenTab"] = "dangnhap";
                return RedirectToAction("Index", "Home");
            }

            if (userId == 0 || !KiemTraMatKhau(MatKhau, passwordHash))
            {
                TempData["LoginError"] = "Email/số điện thoại hoặc mật khẩu không chính xác.";
                TempData["OpenTab"] = "dangnhap";
                TempData["ReturnUrl"] = returnUrl;
                return RedirectToAction("Index", "Home");
            }

            // Lưu thông tin người dùng thật và vai trò vào session
            Session["UserID"] = userId;
            Session["UserCode"] = "FT" + userId.ToString("D6");
            Session["UserName"] = hoTen;
            Session["UserPhone"] = soDienThoai;
            Session["UserRole"] = string.IsNullOrWhiteSpace(vaiTro) ? "User" : vaiTro;

            // Nếu tài khoản có vai trò Admin thì chuyển thẳng vào trang quản trị
            if (string.Equals(Convert.ToString(Session["UserRole"]), "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("LichSuDatCho", "Account");
        }

        // Hiển thị danh sách lịch sử đặt bàn của người dùng đang đăng nhập
        public ActionResult LichSuDatCho()
        {
            int userId;

            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                TempData["OpenTab"] = "dangnhap";
                TempData["ReturnUrl"] = Url.Action("LichSuDatCho", "Account");
                return RedirectToAction("Index", "Home");
            }

            ViewBag.UserCode = Session["UserCode"] ?? ("FT" + userId.ToString("D6"));
            ViewBag.UserPhone = Session["UserPhone"] ?? "";

            var danhSachDatBan = new List<BookingHistoryItem>();
            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return View(danhSachDatBan);
            }

            const string sql = @"
SELECT
    db.MaDatBan,
    COALESCE(n.TenNhaHang, N'Nhà hàng') AS TenNhaHang,
    db.NgayGioDatBan,
    db.SoLuongKhach,
    db.SoDienThoaiLienHe,
    db.YeuCauDacBiet,
    db.TrangThai,
    db.TinNhanAdmin,
    db.ThoiGianTinNhan
FROM dbo.DatBan AS db
LEFT JOIN dbo.NhaHang AS n
    ON n.MaNhaHang = db.MaNhaHang
WHERE db.MaNguoiDung = @MaNguoiDung
ORDER BY db.ThoiDiemTao DESC;";

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                connection.Open();

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        danhSachDatBan.Add(new BookingHistoryItem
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
                            TrangThai = Convert.ToString(reader["TrangThai"]),
                            TinNhanAdmin = reader["TinNhanAdmin"] == DBNull.Value
                                ? ""
                                : Convert.ToString(reader["TinNhanAdmin"]),
                            ThoiGianTinNhan = reader["ThoiGianTinNhan"] == DBNull.Value
                                ? (DateTime?)null
                                : Convert.ToDateTime(reader["ThoiGianTinNhan"])
                        });
                    }
                }
            }

            return View(danhSachDatBan);
        }

        // Hủy lượt đặt bàn của chính người dùng khi đơn vẫn đang chờ xác nhận
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Nhận yêu cầu hủy đặt bàn và cập nhật trạng thái đơn của đúng tài khoản.
        public ActionResult HuyDatBan(int maDatBan)
        {
            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId) || userId <= 0)
            {
                TempData["OpenTab"] = "dangnhap";
                TempData["ReturnUrl"] = Url.Action("LichSuDatCho", "Account");
                return RedirectToAction("Index", "Home");
            }

            if (maDatBan <= 0)
            {
                TempData["BookingMessage"] = "Mã đặt bàn không hợp lệ.";
                TempData["BookingSuccess"] = false;
                return RedirectToAction("LichSuDatCho", "Account", new { section = "history" });
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["BookingMessage"] = "Chưa cấu hình kết nối database.";
                TempData["BookingSuccess"] = false;
                return RedirectToAction("LichSuDatCho", "Account", new { section = "history" });
            }

            try
            {
                // Chỉ cập nhật nếu đơn thuộc tài khoản này và vẫn đang chờ xác nhận
                const string sql = @"
UPDATE dbo.DatBan
SET TrangThai = N'Đã hủy'
WHERE MaDatBan = @MaDatBan
  AND MaNguoiDung = @MaNguoiDung
  AND TrangThai = N'Chờ xác nhận';";

                int affectedRows;
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.Add("@MaDatBan", SqlDbType.Int).Value = maDatBan;
                    command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                    connection.Open();
                    affectedRows = command.ExecuteNonQuery();
                }

                if (affectedRows == 1)
                {
                    TempData["BookingMessage"] = "Đã hủy lượt đặt bàn.";
                    TempData["BookingSuccess"] = true;
                }
                else
                {
                    TempData["BookingMessage"] = "Không thể hủy lượt đặt bàn này. Đơn có thể không thuộc tài khoản của bạn hoặc đã được nhà hàng xử lý.";
                    TempData["BookingSuccess"] = false;
                }
            }
            catch (SqlException)
            {
                TempData["BookingMessage"] = "Không cập nhật được trạng thái đặt bàn. Hãy kiểm tra kết nối SQL Server.";
                TempData["BookingSuccess"] = false;
            }

            return RedirectToAction("LichSuDatCho", "Account", new { section = "history" });
        }

        // Tải thông tin cá nhân của người dùng để hiển thị lên trang chỉnh sửa tài khoản
        [HttpGet]
        public ActionResult ThongTinTaiKhoan()
        {
            int userId;

            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                TempData["OpenTab"] = "dangnhap";
                return RedirectToAction("Index", "Home");
            }

            var model = new AccountProfileViewModel();
            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return View(model);
            }

            const string sql = @"
        SELECT HoTen, Email, SoDienThoai
        FROM dbo.NguoiDung
        WHERE MaNguoiDung = @MaNguoiDung;";

            using (var connection = new SqlConnection(connectionString))
            using (var command = new SqlCommand(sql, connection))
            {
                command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;
                connection.Open();

                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return HttpNotFound();
                    }

                    model.HoTen = Convert.ToString(reader["HoTen"]);
                    model.Email = Convert.ToString(reader["Email"]);
                    model.SoDienThoai = reader["SoDienThoai"] == DBNull.Value
                        ? ""
                        : Convert.ToString(reader["SoDienThoai"]);
                }
            }

            ViewBag.UserCode = Session["UserCode"] ?? ("FT" + userId.ToString("D6"));
            return View(model);
        }

        // Lưu thay đổi thông tin cá nhân của người dùng vào database và cập nhật Session
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra dữ liệu hồ sơ rồi lưu tên, email và số điện thoại vào SQL Server.
        public ActionResult ThongTinTaiKhoan(AccountProfileViewModel model)
        {
            int userId;

            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                TempData["OpenTab"] = "dangnhap";
                return RedirectToAction("Index", "Home");
            }

            ViewBag.UserCode = Session["UserCode"] ?? ("FT" + userId.ToString("D6"));

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["ProfileSuccess"] = "Chưa cấu hình chuỗi kết nối FoodTableDB.";
                return View(model);
            }

            const string sql = @"
        UPDATE dbo.NguoiDung
        SET HoTen = @HoTen,
            Email = @Email,
            SoDienThoai = @SoDienThoai
        WHERE MaNguoiDung = @MaNguoiDung;";

            try
            {
                using (var connection = new SqlConnection(connectionString))
                using (var command = new SqlCommand(sql, connection))
                {
                    command.Parameters.Add("@HoTen", SqlDbType.NVarChar, 120).Value = model.HoTen.Trim();
                    command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = model.Email.Trim();

                    command.Parameters.Add("@SoDienThoai", SqlDbType.NVarChar, 20).Value =
                        string.IsNullOrWhiteSpace(model.SoDienThoai)
                            ? (object)DBNull.Value
                            : model.SoDienThoai.Trim();

                    command.Parameters.Add("@MaNguoiDung", SqlDbType.Int).Value = userId;

                    connection.Open();
                    command.ExecuteNonQuery();
                }
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627)
                {
                    ModelState.AddModelError("Email", "Email này đã được tài khoản khác sử dụng.");
                    return View(model);
                }

                throw;
            }

            Session["UserName"] = model.HoTen.Trim();
            Session["UserPhone"] = model.SoDienThoai ?? "";

            TempData["ProfileSuccess"] = "Đã cập nhật thông tin tài khoản.";
            return RedirectToAction("ThongTinTaiKhoan");
        }

        // Xóa phiên đăng nhập hiện tại và quay về trang chủ
        public ActionResult DangXuat()
        {
            Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        // Đăng ký tài khoản mới, lưu hash mật khẩu vào database và tự động đăng nhập
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra dữ liệu đăng ký, mã hóa mật khẩu và tạo tài khoản mới trong database.
        public ActionResult DangKy(
            string HoTen,
            string SoDienThoai,
            string Email,
            string MatKhau,
            string XacNhanMatKhau)
        {
            HoTen = (HoTen ?? "").Trim();
            SoDienThoai = (SoDienThoai ?? "").Trim();
            Email = (Email ?? "").Trim().ToLowerInvariant();

            if (HoTen.Length == 0 || HoTen.Length > 120)
            {
                TempData["RegisterError"] = "Vui lòng nhập họ tên, tối đa 120 ký tự.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            if (!Regex.IsMatch(SoDienThoai, @"^0[0-9]{9}$"))
            {
                TempData["RegisterError"] = "Số điện thoại cần có 10 chữ số và bắt đầu bằng số 0.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            if (!Regex.IsMatch(Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                TempData["RegisterError"] = "Vui lòng nhập email hợp lệ.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            if (string.IsNullOrEmpty(MatKhau) || MatKhau.Length < 6)
            {
                TempData["RegisterError"] = "Mật khẩu cần có ít nhất 6 ký tự.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            if (MatKhau != XacNhanMatKhau)
            {
                TempData["RegisterError"] = "Mật khẩu xác nhận không khớp.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            string connectionString = GetFoodTableConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                TempData["RegisterError"] = "Website chưa có cấu hình kết nối database.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            string passwordHash = TaoMatKhauHash(MatKhau);
            int userId;

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                using (SqlCommand command = connection.CreateCommand())
                {
                    command.CommandText = @"
INSERT INTO dbo.NguoiDung (HoTen, Email, SoDienThoai, MatKhauHash, VaiTro, TrangThai)
OUTPUT INSERTED.MaNguoiDung
VALUES (@HoTen, @Email, @SoDienThoai, @MatKhauHash, N'User', 1);";

                    command.Parameters.Add("@HoTen", SqlDbType.NVarChar, 120).Value = HoTen;
                    command.Parameters.Add("@Email", SqlDbType.NVarChar, 254).Value = Email;
                    command.Parameters.Add("@SoDienThoai", SqlDbType.NVarChar, 20).Value = SoDienThoai;
                    command.Parameters.Add("@MatKhauHash", SqlDbType.NVarChar, 500).Value = passwordHash;

                    connection.Open();
                    userId = Convert.ToInt32(command.ExecuteScalar());
                }
            }
            catch (SqlException ex)
            {
                TempData["RegisterError"] =
                    (ex.Number == 2601 || ex.Number == 2627)
                        ? "Email này đã được đăng ký."
                        : "Chưa tạo được tài khoản. Hãy kiểm tra kết nối database.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

            // Lưu mã người dùng thật và vai trò mặc định từ SQL vào phiên đăng nhập
            Session["UserID"] = userId;
            Session["UserCode"] = "FT" + userId.ToString("D6");
            Session["UserName"] = HoTen;
            Session["UserPhone"] = SoDienThoai;
            Session["UserRole"] = "User";

            return RedirectToAction("LichSuDatCho", "Account");
        }

        // Xử lý yêu cầu quên mật khẩu và chuyển về tab đăng nhập
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Xử lý yêu cầu đặt lại mật khẩu của tài khoản theo email.
        public ActionResult QuenMatKhau(string Email, string MatKhauMoi)
        {
            TempData["SuccessMessage"] = "Đặt lại mật khẩu thành công! Vui lòng đăng nhập.";
            TempData["OpenTab"] = "dangnhap";
            return RedirectToAction("Index", "Home");
        }

        // Đối chiếu mật khẩu người dùng nhập với chuỗi băm PBKDF2-SHA256 đã lưu
        private static bool KiemTraMatKhau(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
            {
                return false;
            }

            string[] parts = storedHash.Split('$');

            if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256")
            {
                return false;
            }

            int iterations;
            if (!int.TryParse(parts[1], out iterations) ||
                iterations < 10000 ||
                iterations > 1000000)
            {
                return false;
            }

            try
            {
                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expectedHash = Convert.FromBase64String(parts[3]);
                byte[] actualHash;

                using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(
                    password,
                    salt,
                    iterations,
                    HashAlgorithmName.SHA256))
                {
                    actualHash = derive.GetBytes(expectedHash.Length);
                }

                if (actualHash.Length != expectedHash.Length)
                {
                    return false;
                }

                int difference = 0;
                for (int i = 0; i < actualHash.Length; i++)
                {
                    difference |= actualHash[i] ^ expectedHash[i];
                }

                return difference == 0;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        // Tạo chuỗi băm mật khẩu ngẫu nhiên theo chuẩn PBKDF2-SHA256 với salt 16 byte
        private static string TaoMatKhauHash(string password)
        {
            const int iterations = 100000;
            byte[] salt = new byte[16];

            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            byte[] hash;

            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256))
            {
                hash = derive.GetBytes(32);
            }

            return "PBKDF2-SHA256$"
                + iterations + "$"
                + Convert.ToBase64String(salt) + "$"
                + Convert.ToBase64String(hash);
        }
    }
}
