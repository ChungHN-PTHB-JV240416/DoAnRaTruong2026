using System;
using System.Web.Mvc;
using PhoneStore_New.Services.AI;

namespace PhoneStore_New.Areas.Admin.Controllers
{
    [Authorize(Roles = "admin")]
    public class AiController : Controller
    {
        // Action này sẽ được gọi khi bấm nút "Huấn luyện AI"
        public ActionResult Train()
        {
            // 1. Khởi tạo dịch vụ AI qua cổng Interface
            IRecommendationService aiService = new MLNetRecommendationService();

            try
            {
                // 2. Ra lệnh cho AI học (Train) và kiểm tra kết quả
                bool isSuccess = aiService.TrainModel();

                if (isSuccess)
                {
                    TempData["Message"] = "✅ Huấn luyện AI thành công! Hệ thống đã học được các xu hướng mua hàng mới.";
                }
                else
                {
                    // Nếu trả về false -> Báo lỗi rõ ràng cho Admin hiểu
                    TempData["Message"] = "⚠️ Không thể huấn luyện: Cần ít nhất 5 đơn hàng ở trạng thái 'Hoàn tất' (Completed) để AI có dữ liệu học.";
                }
            }
            catch (Exception ex)
            {
                TempData["Message"] = "❌ Lỗi hệ thống: " + ex.Message;
            }

            // 3. Xong việc thì quay về trang Quản lý đơn hàng (Trang này chắc chắn tồn tại)
            return RedirectToAction("Index", "OrderAdmin", new { area = "Admin" });
        }
    }
}