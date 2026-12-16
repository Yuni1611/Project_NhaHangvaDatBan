namespace Project_NhaHangvaDatBan.Models
{
    // Model đại diện cho một nhà hàng nằm trong danh sách yêu thích của người dùng
    public class FavoriteRestaurantItem
    {
        // Mã định danh nhà hàng (dạng chuỗi để đồng bộ với phía client/JSON)
        public string Id { get; set; }

        // Tên nhà hàng
        public string Name { get; set; }

        // Thông tin phụ tóm tắt của nhà hàng (thường gồm khu vực và/hoặc địa chỉ)
        public string Meta { get; set; }

        // Đường dẫn ảnh đại diện của nhà hàng
        public string Image { get; set; }
    }
}