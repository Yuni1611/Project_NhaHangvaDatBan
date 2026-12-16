using System.Web;
using System.Web.Mvc;

namespace Project_NhaHangvaDatBan
{
    // Cấu hình các bộ lọc (filter) áp dụng toàn cục cho ứng dụng ASP.NET MVC
    public class FilterConfig
    {
        // Đăng ký các global filter vào GlobalFilterCollection
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            // Bộ lọc xử lý lỗi chung và chuyển hướng đến trang lỗi thân thiện khi xảy ra ngoại lệ
            filters.Add(new HandleErrorAttribute());
        }
    }
}