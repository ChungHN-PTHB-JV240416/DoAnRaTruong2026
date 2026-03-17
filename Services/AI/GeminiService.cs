using System;
using System.Collections.Generic;
using System.Linq;
using System.Net; // QUAN TRỌNG: Thư viện để bật TLS 1.2
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using PhoneStore_New.Models;

namespace PhoneStore_New.Services.AI
{
    public class GeminiService
    {
        // 1. ĐÂY LÀ KEY MỚI BẠN VỪA GỬI (Đã điền sẵn)
        private readonly string _apiKey = "AIzaSyBtyBwAvPyWX9ej738rqEws_IodIZZX698";

        // 2. Dùng Model mới nhất 'gemini-1.5-flash' (Nhanh và Free cho Key mới)
        private readonly string _apiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash:generateContent";

        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer();

        public GeminiService()
        {
            // [CỰC KỲ QUAN TRỌNG]
            // Các web ASP.NET cũ (như đồ án này) mặc định dùng giao thức bảo mật cũ (TLS 1.0) nên bị Google chặn.
            // Dòng này ép hệ thống dùng TLS 1.2 để kết nối thành công.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public async Task<string> GetAdviceAsync(string userMessage, List<Product> products)
        {
            // 3. Chuẩn bị dữ liệu để dạy AI (Context)
            // Lấy 20 sản phẩm tiêu biểu gửi lên cho AI tham khảo giá
            string productContext = "Bạn là nhân viên tư vấn của cửa hàng PhoneStore. Dưới đây là bảng giá hiện tại:\n";
            foreach (var p in products.Take(20))
            {
                decimal price = p.Price;
                if (p.DiscountPercentage > 0) price = p.Price * (1 - (decimal)p.DiscountPercentage / 100);
                productContext += $"- {p.Name}: {price:N0}đ\n";
            }
            productContext += "\nQUY TẮC: Trả lời ngắn gọn, thân thiện bằng tiếng Việt. Nếu khách hỏi ngoài lề, hãy lái về chủ đề điện thoại.";

            // 4. Đóng gói dữ liệu gửi đi
            var requestBody = new
            {
                contents = new[] { new { parts = new[] { new { text = productContext + "\n\nKhách hỏi: " + userMessage } } } }
            };
            var jsonContent = _serializer.Serialize(requestBody);

            using (var client = new HttpClient())
            {
                string url = $"{_apiUrl}?key={_apiKey}";

                try
                {
                    var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                    var response = await client.PostAsync(url, content);
                    var responseString = await response.Content.ReadAsStringAsync();

                    // THÀNH CÔNG (200 OK)
                    if (response.IsSuccessStatusCode)
                    {
                        dynamic jsonResponse = _serializer.Deserialize<dynamic>(responseString);
                        if (jsonResponse["candidates"] != null && jsonResponse["candidates"].Length > 0)
                        {
                            // Trả về câu trả lời của AI
                            return jsonResponse["candidates"][0]["content"]["parts"][0]["text"];
                        }
                        return "Xin lỗi, hiện tại em chưa nghĩ ra câu trả lời.";
                    }

                    // NẾU CÓ LỖI: Trả về thông báo lỗi chi tiết để debug
                    return $"Lỗi kết nối Google ({response.StatusCode}): {responseString}";
                }
                catch (Exception ex)
                {
                    return "Lỗi mạng nội bộ: " + ex.Message;
                }
            }
        }
    }
}




