using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace Project_NhaHangvaDatBan
{
    // Cấu hình bảng định tuyến URL cho ứng dụng ASP.NET MVC
    public class RouteConfig
    {
        // Đăng ký các quy tắc định tuyến URL vào RouteCollection
        public static void RegisterRoutes(RouteCollection routes)
        {
            // Bỏ qua các yêu cầu truy cập file tài nguyên hệ thống (.axd)
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            // Tuyến mặc định ánh xạ URL theo dạng /{Controller}/{Action}/{Id}, mặc định mở Home/Index
            routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional }
            );
        }
    }
}