using System.Web;
using System.Web.Optimization;

namespace Project_NhaHangvaDatBan
{
    // Cấu hình gom nhóm và tối ưu tài nguyên JS/CSS cho ứng dụng ASP.NET MVC
    public class BundleConfig
    {
        // Đăng ký các bundle script và stylesheet vào BundleCollection
        public static void RegisterBundles(BundleCollection bundles)
        {
            // Bundle thư viện jQuery
            bundles.Add(new ScriptBundle("~/bundles/jquery")
                .Include("~/Scripts/jquery-{version}.js"));

            // Bundle thư viện kiểm tra hợp lệ biểu mẫu (jQuery Validation)
            bundles.Add(new ScriptBundle("~/bundles/jqueryval")
                .Include("~/Scripts/jquery.validate*"));

            // Bundle Modernizr hỗ trợ nhận diện tính năng trình duyệt
            bundles.Add(new ScriptBundle("~/bundles/modernizr")
                .Include("~/Scripts/modernizr-*"));

            // Bundle script của Bootstrap
            bundles.Add(new ScriptBundle("~/bundles/bootstrap")
                .Include("~/Scripts/bootstrap.bundle.js"));

            // Bundle CSS chính gồm Bootstrap và stylesheet tùy chỉnh của dự án
            bundles.Add(new StyleBundle("~/Content/css")
                .Include(
                    "~/Content/bootstrap.css",
                    "~/Content/Site.css"
                ));
        }
    }
}