using System;
using System.Linq;
using System.Web.Mvc;
using PhoneStore_New.Models;
using System.Data.Entity;

namespace PhoneStore_New.Controllers
{
    [Authorize]
    public class UserController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        private int GetCurrentUserId()
        {
            if (Session["UserId"] != null) return (int)Session["UserId"];

            if (User.Identity.IsAuthenticated)
            {
                var username = User.Identity.Name;
                var user = db.Users.FirstOrDefault(u => u.Username == username);
                if (user != null)
                {
                    Session["UserId"] = user.UserId;
                    Session["UserType"] = user.user_type;
                    return user.UserId;
                }
            }
            return 0;
        }

        // =========================================================
        public new ActionResult Profile()
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var userModel = db.Users.Find(userId);
            return View(userModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(PhoneStore_New.Models.User model)
        {
            int userId = GetCurrentUserId();
            var userInDb = db.Users.Find(userId);

            if (userInDb != null)
            {
                userInDb.FirstName = model.FirstName;
                userInDb.LastName = model.LastName;
                userInDb.PhoneNumber = model.PhoneNumber;
                userInDb.Address = model.Address;

                db.SaveChanges();
                TempData["Message"] = "Cập nhật thông tin thành công!";
            }
            else
            {
                TempData["Error"] = "Không tìm thấy thông tin.";
            }

            return RedirectToAction("Profile");
        }

        public ActionResult OrderHistory()
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var orders = db.Orders
                           .Where(o => o.UserId == userId)
                           .OrderByDescending(o => o.OrderDate)
                           .ToList();
            return View(orders);
        }

        public ActionResult OrderDetails(int id)
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var order = db.Orders.FirstOrDefault(o => o.OrderId == id && o.UserId == userId);

            if (order == null)
            {
                TempData["Error"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("OrderHistory");
            }
            return View(order);
        }

        // --- LOGIC HỦY ĐƠN HÀNG (ĐÃ FIX CHUẨN) ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RequestCancelOrder(int orderId, string reason)
        {
            // 1. Lấy User hiện tại
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            // 2. Tìm đơn hàng
            var order = db.Orders.FirstOrDefault(o => o.OrderId == orderId && o.UserId == userId);

            if (order == null)
            {
                TempData["Error"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("OrderHistory");
            }

            // 3. KIỂM TRA TRẠNG THÁI CHẶT CHẼ
            string st = order.Status != null ? order.Status.ToLower() : "";

            // Các trạng thái KHÔNG THỂ HỦY (Đã giao, Đã xong, Đã hủy)
            // Bao gồm cả check số (2=Shipping, 3=Completed, 4=Cancelled) và check chữ
            if (st == "shipping" || st == "2" ||
                st == "completed" || st == "paid" || st == "3" ||
                st == "cancelled" || st == "4")
            {
                TempData["Error"] = "Đơn hàng đang được vận chuyển hoặc đã hoàn tất, không thể hủy!";
                return RedirectToAction("OrderHistory");
            }

            // Nếu đang yêu cầu hủy rồi (Status = 5) thì báo luôn
            if (st == "5")
            {
                TempData["Error"] = "Bạn đã gửi yêu cầu hủy cho đơn này rồi. Vui lòng chờ.";
                return RedirectToAction("OrderHistory");
            }

            // 4. XỬ LÝ YÊU CẦU HỦY (Chấp nhận: pending, 0, 1)
            // 4.1. Cập nhật trạng thái đơn hàng sang "5" (Đang yêu cầu hủy)
            order.Status = "5";
            order.UserCancelReason = reason;

            // 4.2. Tự động tạo Ticket gửi Admin
            var contactTicket = new Contact
            {
                UserId = userId,
                // Gộp tiêu đề vào nội dung vì DB không có cột Subject
                Message = "[YÊU CẦU HỦY ĐƠN HÀNG #" + orderId + "]\n--------------------\nLý do: " + reason,
                CreatedAt = DateTime.Now,
                Status = 0, // 0 = Chưa xử lý
                IsRead = false
            };
            db.Contacts.Add(contactTicket);

            db.SaveChanges();
            TempData["Message"] = "Đã gửi yêu cầu hủy. Vui lòng chờ Admin xác nhận.";

            return RedirectToAction("OrderHistory");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}