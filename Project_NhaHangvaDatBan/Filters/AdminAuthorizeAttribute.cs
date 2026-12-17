using System;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace Project_NhaHangvaDatBan.Filters
{
    // Attribute kiểm tra quyền Admin trước khi cho phép truy cập các action quản trị
    public class AdminAuthorizeAttribute : AuthorizeAttribute
    {
        // Kiểm tra phiên đăng nhập và vai trò Admin trước khi cho phép truy cập.
        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            if (httpContext == null || httpContext.Session == null)
            {
                return false;
            }

            object userId = httpContext.Session["UserID"];
            string role = Convert.ToString(httpContext.Session["UserRole"]);

            return userId != null && string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
        }

        // Chuyển người chưa có quyền Admin về trang chủ và mở thông báo đăng nhập.
        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            filterContext.Controller.TempData["LoginError"] = "Vui lòng đăng nhập bằng tài khoản Admin để truy cập trang quản trị.";
            filterContext.Controller.TempData["OpenTab"] = "dangnhap";

            filterContext.Result = new RedirectToRouteResult(
                new RouteValueDictionary(new
                {
                    controller = "Home",
                    action = "Index"
                })
            );
        }
    }
}