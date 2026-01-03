using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using PhoneStore_New.Models;
using PhoneStore_New.Services.AI; // Nhớ dòng này

namespace PhoneStore_New.Controllers
{
    public class ChatController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        [HttpPost]
        public async Task<JsonResult> SendMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
                return Json(new { success = false, answer = "Bạn chưa nhập câu hỏi." });

            // 1. Lấy dữ liệu sản phẩm (Ưu tiên lấy hàng còn trong kho)
            var products = db.Products
                             .Where(p => p.StockQuantity > 0)
                             .ToList();

            // 2. Gọi Groq AI (Llama 3)
            GroqService ai = new GroqService();
            string aiAnswer = await ai.GetAdviceAsync(message, products);

            // 3. Trả về
            return Json(new { success = true, answer = aiAnswer });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}