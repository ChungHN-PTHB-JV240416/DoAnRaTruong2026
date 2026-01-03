using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PhoneStore_New.Models;

namespace PhoneStore_New.Services.AI
{
    public class FakeAIService
    {
        public string ProcessRequest(string userMessage, PhoneStoreDBEntities db)
        {
            string msg = userMessage.ToLower().Trim();

            // 1. Lọc trước danh sách: Chỉ lấy sản phẩm ĐIỆN THOẠI (Loại bỏ chuột, sạc, tai nghe...)
            // Nếu bảng Product có CategoryID thì dùng CategoryID sẽ chuẩn hơn. 
            // Ở đây mình dùng cách lọc theo tên để chắc chắn chạy được.
            var allPhones = db.Products.Where(p => p.StockQuantity > 0
                                                && !p.Name.Contains("Chuột")
                                                && !p.Name.Contains("Tai nghe")
                                                && !p.Name.Contains("Sạc")
                                                && !p.Name.Contains("Cáp")
                                                && !p.Name.Contains("Ốp")).ToList();

            // =================================================================================
            // XỬ LÝ GIÁ TIỀN (FIX LỖI 100Đ)
            // =================================================================================
            // Regex bắt số + đơn vị (VD: 100 triệu, 5 tr, 500 k)
            var moneyMatch = Regex.Match(msg, @"(\d+)\s*(triệu|tr|củ|k|nghìn)?");
            if (moneyMatch.Success && (msg.Contains("giá") || msg.Contains("tầm") || msg.Contains("dưới") || msg.Contains("trên")))
            {
                decimal number = decimal.Parse(moneyMatch.Groups[1].Value);
                string unit = moneyMatch.Groups[2].Value; // Đơn vị: triệu, tr, k...
                decimal budget = number;

                // Xử lý đơn vị tiền tệ chuẩn xác
                if (unit.Contains("tr") || unit.Contains("củ") || unit.Contains("triệu"))
                {
                    budget = number * 1000000;
                }
                else if (unit.Contains("k") || unit.Contains("nghìn"))
                {
                    budget = number * 1000;
                }
                else if (number < 100) // Nếu khách chỉ gõ "tầm 10", "tầm 20" -> Tự hiểu là triệu
                {
                    budget = number * 1000000;
                }

                string direction = "dưới"; // Mặc định tìm dưới mức giá
                if (msg.Contains("trên") || msg.Contains("hơn")) direction = "trên";
                if (msg.Contains("tầm") || msg.Contains("khoảng")) direction = "tầm";

                List<Product> results = new List<Product>();

                if (direction == "dưới")
                    results = allPhones.Where(p => p.Price <= budget).OrderByDescending(p => p.Price).Take(3).ToList();
                else if (direction == "trên")
                    results = allPhones.Where(p => p.Price >= budget).OrderBy(p => p.Price).Take(3).ToList();
                else // "tầm" -> Lấy dao động biên độ 2 triệu
                    results = allPhones.Where(p => p.Price >= budget - 2000000 && p.Price <= budget + 2000000)
                                       .OrderBy(p => Math.Abs((decimal)p.Price - budget)) // Ưu tiên giá sát nhất
                                       .Take(3).ToList();

                if (results.Any())
                    return BuildResponse($"💰 **Điện thoại tầm giá {budget:N0}đ:**", results);
                else
                    return $"💰 Với tầm giá **{budget:N0}đ**, hiện shop chưa có mẫu điện thoại nào phù hợp ạ. Bạn thử tìm mức giá khác xem sao nhé!";
            }

            // =================================================================================
            // CÁC LOGIC KHÁC (Giữ nguyên)
            // =================================================================================

            // ... (Copy lại phần So sánh, Pin trâu, Gaming, Đơn hàng từ code trước vào đây nếu muốn giữ) ...
            // Để code gọn, mình chỉ fix phần lỗi giá và tìm kiếm ở đây.

            // TÌM KIẾM CƠ BẢN (FALLBACK)
            var search = allPhones.Where(p => msg.Contains(p.Name.ToLower()) ||
                                           (msg.Contains("iphone") && p.Name.ToLower().Contains("iphone")) ||
                                           (msg.Contains("samsung") && p.Name.ToLower().Contains("samsung")))
                                  .OrderByDescending(p => p.Price).Take(3).ToList();

            if (search.Any()) return BuildResponse("🔍 **Sản phẩm bạn tìm:**", search);

            return "👋 Chào bạn! Bạn cần tìm điện thoại tầm giá nào (ví dụ: 'dưới 10 triệu') hay dòng máy nào (iPhone, Samsung) để mình tư vấn nhé?";
        }

        private string BuildResponse(string title, List<Product> products)
        {
            string reply = title + "\n\n";
            foreach (var p in products)
            {
                decimal finalPrice = p.Price;
                if (p.DiscountPercentage > 0) finalPrice = p.Price * (1 - (decimal)p.DiscountPercentage / 100);
                reply += $"📱 **{p.Name}**\n   💲 Giá: {finalPrice:N0}đ\n";
            }
            return reply + "\n👉 Bấm vào tên sản phẩm để xem chi tiết ạ!";
        }
    }
}