using Project_NhaHangvaDatBan.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Mvc;
using System.Linq;

namespace Project_NhaHangvaDatBan.Controllers
{
    
    public class AccountController : Controller
    {
        private List<FavoriteRestaurantItem> GetSessionFavorites()
        {
            var list = Session["FavoriteRestaurants"] as List<FavoriteRestaurantItem>;
            if (list == null)
            {
                list = new List<FavoriteRestaurantItem>();
                Session["FavoriteRestaurants"] = list;
            }
            return list;
        }

        [HttpGet]
        public JsonResult GetFavorites()
        {
            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                return Json(new { success = false, items = new object[0] }, JsonRequestBehavior.AllowGet);
            }

            return Json(new { success = true, items = GetSessionFavorites() }, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        public JsonResult ToggleFavorite(string id, string name, string meta, string image)
        {
            int userId;
            if (!int.TryParse(Convert.ToString(Session["UserID"]), out userId))
            {
                return Json(new { success = false, requireLogin = true });
            }

            id = (id ?? "").Trim();
            if (string.IsNullOrEmpty(id))
            {
                return Json(new { success = false, message = "Thiếu mã nhà hàng." });
            }

            var list = GetSessionFavorites();
            var existing = list.FirstOrDefault(x => x.Id == id);
            bool isSaved;

            if (existing != null)
            {
                list.Remove(existing);
                isSaved = false;
            }
            else
            {
                list.Add(new FavoriteRestaurantItem
                {
                    Id = id,
                    Name = (name ?? "").Trim(),
                    Meta = (meta ?? "").Trim(),
                    Image = (image ?? "").Trim()
                });
                isSaved = true;
            }

            Session["FavoriteRestaurants"] = list;
            return Json(new { success = true, isSaved = isSaved });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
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

            ConnectionStringSettings settings =
                ConfigurationManager.ConnectionStrings["FoodTableDB"];

            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                TempData["LoginError"] = "Website chưa có cấu hình kết nối database.";
                TempData["OpenTab"] = "dangnhap";
                return RedirectToAction("Index", "Home");
            }

            int userId = 0;
            string hoTen = "";
            string soDienThoai = "";
            string passwordHash = null;

            try
            {
                using (SqlConnection connection = new SqlConnection(settings.ConnectionString))
                using (SqlCommand command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT MaNguoiDung, HoTen, SoDienThoai, MatKhauHash
FROM dbo.NguoiDung
WHERE (Email = @TaiKhoan OR SoDienThoai = @TaiKhoan)
  AND TrangThai = 1;";

                    command.Parameters.Add("@TaiKhoan", SqlDbType.NVarChar, 254)
                        .Value = EmailOrPhone;

                    connection.Open();

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            userId = reader.GetInt32(0);
                            hoTen = reader.GetString(1);
                            soDienThoai = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            passwordHash = reader.IsDBNull(3) ? null : reader.GetString(3);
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

            // Lưu mã người dùng thật trong database vào session.
            Session["UserID"] = userId;
            Session["UserCode"] = "FT" + userId.ToString("D6");
            Session["UserName"] = hoTen;
            Session["UserPhone"] = soDienThoai;

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("LichSuDatCho", "Account");
        }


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
            string connectionString =
                ConfigurationManager.ConnectionStrings["FoodTableDB"].ConnectionString;

            const string sql = @"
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
                            TrangThai = Convert.ToString(reader["TrangThai"])
                        });
                    }
                }
            }

            return View(danhSachDatBan);
        }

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
            string connectionString =
                ConfigurationManager.ConnectionStrings["FoodTableDB"].ConnectionString;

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

        [HttpPost]
        [ValidateAntiForgeryToken]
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

            string connectionString =
                ConfigurationManager.ConnectionStrings["FoodTableDB"].ConnectionString;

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

        public ActionResult DangXuat()
        {
            Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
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

            ConnectionStringSettings settings =
                ConfigurationManager.ConnectionStrings["FoodTableDB"];

            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                TempData["RegisterError"] = "Website chưa có cấu hình kết nối database.";
                TempData["OpenTab"] = "dangky";
                return RedirectToAction("Index", "Home");
            }

        string passwordHash = TaoMatKhauHash(MatKhau);
            int userId;

            try
            {
                using (SqlConnection connection = new SqlConnection(settings.ConnectionString))
                using (SqlCommand command = connection.CreateCommand())
                {
                    command.CommandText = @" INSERT INTO dbo.NguoiDung (HoTen, Email, SoDienThoai, MatKhauHash, VaiTro, TrangThai) OUTPUT INSERTED.MaNguoiDung VALUES (@HoTen, @Email, @SoDienThoai, @MatKhauHash, N'User', 1);";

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

            // Lưu mã người dùng thật từ SQL vào phiên đăng nhập.
            Session["UserID"] = userId;
            Session["UserCode"] = "FT" + userId.ToString("D6");
            Session["UserName"] = HoTen;
            Session["UserPhone"] = SoDienThoai;

            return RedirectToAction("LichSuDatCho", "Account");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult QuenMatKhau(string Email, string MatKhauMoi)
        {
            TempData["SuccessMessage"] = "Đặt lại mật khẩu thành công! Vui lòng đăng nhập.";
            TempData["OpenTab"] = "dangnhap";
            return RedirectToAction("Index", "Home");
        }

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