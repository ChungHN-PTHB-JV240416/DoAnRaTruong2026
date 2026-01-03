using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using PhoneStore_New.Models;

namespace PhoneStore_New.Areas.Admin.Controllers
{
    [Authorize(Roles = "admin")]
    public class ContactController : Controller
    {
        private PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        // 1. Danh sách yêu cầu hỗ trợ (ĐÃ SỬA: Thêm logic lấy trạng thái đơn)
        public ActionResult Index()
        {
            var items = db.Contacts.OrderByDescending(c => c.CreatedAt).ToList();

            // [QUAN TRỌNG] Tạo Dictionary để lưu trạng thái đơn hàng tương ứng với từng Ticket
            var orderStatusMap = new Dictionary<int, string>();
            var orderColorMap = new Dictionary<int, string>();

            foreach (var item in items)
            {
                string stText = "-";
                string stColor = "default";

                // 1. Tìm mã đơn hàng trong nội dung tin nhắn (VD: #25)
                int orderId = ExtractOrderId(item.Message);

                if (orderId > 0)
                {
                    var order = db.Orders.Find(orderId);
                    if (order != null)
                    {
                        // Logic xác định trạng thái hiển thị chi tiết
                        // Ưu tiên check Hoàn trả trước
                        if (order.ReturnStatus == 1) { stText = "⚠️ Yêu cầu hoàn hàng"; stColor = "warning"; }
                        else if (order.ReturnStatus == 2) { stText = "📦 Chờ hàng về"; stColor = "info"; }
                        else if (order.ReturnStatus == 4) { stText = "✅ Đã hoàn tiền"; stColor = "success"; }
                        else if (order.ReturnStatus == -1) { stText = "⛔ Từ chối hoàn"; stColor = "danger"; }

                        // Check trạng thái đơn thường
                        else if (order.Status == "cancelled" || order.Status == "4") { stText = "⛔ Đã hủy đơn"; stColor = "danger"; }
                        else if (order.Status == "completed") { stText = "✅ Hoàn tất"; stColor = "success"; }
                        else if (order.Status == "5") { stText = "⚠️ Yêu cầu hủy"; stColor = "warning"; }
                        else if (order.Status == "1") { stText = "Đã xác nhận"; stColor = "info"; }
                        else if (order.Status == "shipping" || order.Status == "2") { stText = "Đang giao"; stColor = "primary"; }
                        else { stText = "Đơn đang xử lý"; stColor = "default"; }
                    }
                }

                orderStatusMap[item.Id] = stText;
                orderColorMap[item.Id] = stColor;
            }

            // Truyền dữ liệu sang View
            ViewBag.OrderStatusMap = orderStatusMap;
            ViewBag.OrderColorMap = orderColorMap;

            return View(items);
        }

        // 2. Xem chi tiết & Load lịch sử chat
        public ActionResult Detail(int id)
        {
            var item = db.Contacts.Find(id);

            if (item != null)
            {
                if (item.IsRead != true)
                {
                    item.IsRead = true;
                    db.SaveChanges();
                }

                ViewBag.Replies = db.ContactReplies.Where(r => r.ContactId == id).OrderBy(r => r.CreatedAt).ToList();

                int orderId = ExtractOrderId(item.Message);
                if (orderId > 0)
                {
                    ViewBag.RelatedOrder = db.Orders.Find(orderId);
                }
                return View(item);
            }
            return RedirectToAction("Index");
        }

        // 3. Xử lý Reply
        [HttpPost]
        [ValidateInput(false)]
        public ActionResult Reply(int contactId, string message, string actionType)
        {
            try
            {
                var ticket = db.Contacts.Find(contactId);
                if (ticket == null) return HttpNotFound();

                string redirectUrl = Url.Action("Detail", new { id = contactId });

                // Logic xử lý reply đặc biệt nếu cần (hiện tại logic chính nằm ở OrderAdminController)
                if (actionType == "Normal" && string.IsNullOrEmpty(message))
                {
                    TempData["Error"] = "Vui lòng nhập nội dung.";
                    return RedirectToAction("Detail", new { id = contactId });
                }

                if (!string.IsNullOrEmpty(message))
                {
                    db.ContactReplies.Add(new ContactReply
                    {
                        ContactId = contactId,
                        Message = message,
                        IsAdmin = true,
                        CreatedAt = DateTime.Now
                    });
                }

                ticket.Status = 1;
                ticket.IsRead = true;
                db.SaveChanges();

                return Redirect(redirectUrl);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi: " + ex.Message;
                return RedirectToAction("Detail", new { id = contactId });
            }
        }

        // Hàm tách mã đơn hàng từ tin nhắn (VD: "Yêu cầu hủy đơn #25" -> trả về 25)
        private int ExtractOrderId(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return 0;
            try
            {
                var match = System.Text.RegularExpressions.Regex.Match(msg, @"#(\d+)");
                if (match.Success) return int.Parse(match.Groups[1].Value);
            }
            catch { }
            return 0;
        }

        public ActionResult Delete(int id)
        {
            var item = db.Contacts.Find(id);
            if (item != null)
            {
                db.ContactReplies.RemoveRange(db.ContactReplies.Where(r => r.ContactId == id));
                db.Contacts.Remove(item);
                db.SaveChanges();
            }
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing) { if (disposing) db.Dispose(); base.Dispose(disposing); }
    }
}