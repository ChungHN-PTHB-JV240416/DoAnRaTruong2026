using System;
using System.Collections.Generic;
using System.Linq;
using System.Net; // Bắt buộc để bật TLS 1.2
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using PhoneStore_New.Models;

namespace PhoneStore_New.Services.AI
{
    public class GroqService
    {
        // Key của bạn (vẫn dùng được bình thường)
        private readonly string _apiKey = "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";

        // Endpoint
        private readonly string _apiUrl = "https://api.groq.com/openai/v1/chat/completions";

        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer();

        public GroqService()
        {
            // [QUAN TRỌNG] Bật giao thức bảo mật mới nhất
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public async Task<string> GetAdviceAsync(string userMessage, List<Product> products)
        {
            // 1. Chuẩn bị dữ liệu sản phẩm
            string productContext = "Bạn là nhân viên tư vấn của PhoneStore. Dưới đây là bảng giá và tồn kho:\n";

            // Lấy 25 sản phẩm tiêu biểu (Sắp xếp theo giá giảm dần để ưu tiên hàng xịn)
            foreach (var p in products.OrderByDescending(x => x.Price).Take(25))
            {
                decimal price = p.Price;
                if (p.DiscountPercentage > 0) price = p.Price * (1 - (decimal)p.DiscountPercentage / 100);

                productContext += $"- {p.Name}: {price:N0}đ\n";
            }
            productContext += "\nQUY TẮC:\n" +
                              "- Trả lời ngắn gọn, thân thiện bằng tiếng Việt.\n" +
                              "- Nếu khách hỏi so sánh, hãy dùng giá trong danh sách để so sánh.\n" +
                              "- Chỉ tư vấn sản phẩm có trong danh sách trên.";

            // 2. Cấu trúc JSON gửi lên Groq
            // [ĐÃ SỬA]: Dùng model 'llama-3.3-70b-versatile' (Mới nhất, chưa bị xóa)
            var requestBody = new
            {
                model = "llama-3.3-70b-versatile",
                messages = new[]
                {
                    new { role = "system", content = productContext },
                    new { role = "user", content = userMessage }
                },
                temperature = 0.5,
                max_tokens = 800
            };

            var jsonContent = _serializer.Serialize(requestBody);

            using (var client = new HttpClient())
            {
                // Thêm Header xác thực
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

                try
                {
                    var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                    var response = await client.PostAsync(_apiUrl, content);
                    var responseString = await response.Content.ReadAsStringAsync();

                    // THÀNH CÔNG (200 OK)
                    if (response.IsSuccessStatusCode)
                    {
                        dynamic jsonResponse = _serializer.Deserialize<dynamic>(responseString);
                        // Lấy câu trả lời từ JSON
                        return jsonResponse["choices"][0]["message"]["content"];
                    }

                    // XỬ LÝ LỖI
                    return $"Lỗi AI ({response.StatusCode}): {responseString}";
                }
                catch (Exception ex)
                {
                    return "Lỗi kết nối mạng: " + ex.Message;
                }
            }
        }
    }
}