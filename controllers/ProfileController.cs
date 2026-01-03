using System;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Data.Entity;
using PhoneStore_New.Models;
using PhoneStore_New.Models.ViewModels;

namespace PhoneStore_New.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        // ==========================================
        // CÁC HÀM HỖ TRỢ (HELPERS)
        // ==========================================

        private int GetCurrentUserId()
        {
            if (Session["UserId"] != null) return Convert.ToInt32(Session["UserId"]);
            if (User.Identity.IsAuthenticated)
            {
                if (int.TryParse(User.Identity.Name, out int uid)) return uid;
                var u = db.Users.FirstOrDefault(x => x.Username == User.Identity.Name);
                if (u != null) return u.UserId;
            }
            return 0;
        }

        private User GetCurrentUser()
        {
            int uid = GetCurrentUserId();
            if (uid == 0) return null;
            return db.Users.Find(uid);
        }

        // ==========================================
        // PHẦN 1: QUẢN LÝ THÔNG TIN CÁ NHÂN
        // ==========================================

        public ActionResult Index(string message)
        {
            var user = GetCurrentUser();
            if (user == null) return RedirectToAction("Logout", "Login");

            var model = new ProfileViewModel
            {
                UserId = user.UserId,
                Username = user.Username,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Address = user.Address,
                AvatarUrl = user.AvatarUrl,
                Message = (TempData["Message"] as string) ?? message
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Index(ProfileViewModel model)
        {
            if (ModelState.IsValid)
            {
                var userToUpdate = db.Users.Find(model.UserId);
                if (userToUpdate == null) return HttpNotFound();

                string newAvatarPath = userToUpdate.AvatarUrl;

                if (model.ImageFile != null && model.ImageFile.ContentLength > 0)
                {
                    var uploadDir = Server.MapPath("~/uploads/avatars/");
                    if (!Directory.Exists(uploadDir)) Directory.CreateDirectory(uploadDir);

                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(model.ImageFile.FileName);
                    var path = Path.Combine(uploadDir, fileName);

                    model.ImageFile.SaveAs(path);
                    newAvatarPath = "~/uploads/avatars/" + fileName;

                    // Xóa ảnh cũ nếu có và khác ảnh mặc định
                    if (!string.IsNullOrEmpty(model.AvatarUrl) && model.AvatarUrl != newAvatarPath && !model.AvatarUrl.Contains("default"))
                    {
                        try
                        {
                            var oldFilePath = Server.MapPath(model.AvatarUrl);
                            if (System.IO.File.Exists(oldFilePath)) System.IO.File.Delete(oldFilePath);
                        }
                        catch { /* Bỏ qua lỗi xóa file */ }
                    }
                }

                userToUpdate.FirstName = model.FirstName;
                userToUpdate.LastName = model.LastName;
                userToUpdate.Email = model.Email;
                userToUpdate.PhoneNumber = model.PhoneNumber;
                userToUpdate.Address = model.Address;
                userToUpdate.AvatarUrl = newAvatarPath;

                db.Entry(userToUpdate).State = EntityState.Modified;
                db.SaveChanges();

                Session["FirstName"] = userToUpdate.FirstName;
                TempData["Message"] = "Hồ sơ của bạn đã được cập nhật thành công!";
                return RedirectToAction("Index");
            }

            return View(model);
        }

        // ==========================================
        // PHẦN 2: HỘP THƯ HỖ TRỢ (TICKET SYSTEM)
        // ==========================================

        public ActionResult MyTickets()
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var tickets = db.Contacts
                            .Where(c => c.UserId == userId)
                            .OrderByDescending(c => c.CreatedAt)
                            .ToList();
            return View(tickets);
        }

        public ActionResult TicketDetail(int id)
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var ticket = db.Contacts.FirstOrDefault(c => c.Id == id && c.UserId == userId);
            if (ticket == null) return HttpNotFound();

            ViewBag.Replies = db.ContactReplies
                                .Where(r => r.ContactId == id)
                                .OrderBy(r => r.CreatedAt)
                                .ToList();

            return View(ticket);
        }

        [HttpPost]
        public ActionResult UserReply(int contactId, string message)
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var ticket = db.Contacts.FirstOrDefault(c => c.Id == contactId && c.UserId == userId);
            if (ticket == null) return HttpNotFound();

            if (!string.IsNullOrEmpty(message))
            {
                var reply = new ContactReply
                {
                    ContactId = contactId,
                    Message = message,
                    IsAdmin = false,
                    CreatedAt = DateTime.Now
                };
                db.ContactReplies.Add(reply);

                ticket.IsRead = false;
                ticket.Status = 0; // Mở lại ticket

                db.SaveChanges();
            }

            return RedirectToAction("TicketDetail", new { id = contactId });
        }

        // ==========================================
        // PHẦN 3: ĐỔI MẬT KHẨU
        // ==========================================

        public ActionResult ChangePassword()
        {
            if (GetCurrentUserId() == 0) return RedirectToAction("Logout", "Login");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            int userId = GetCurrentUserId();
            var user = db.Users.Find(userId);
            if (user == null) return RedirectToAction("Logout", "Login");

            if (!System.Web.Helpers.Crypto.VerifyHashedPassword(user.PasswordHash, model.OldPassword))
            {
                ModelState.AddModelError("OldPassword", "Mật khẩu hiện tại không chính xác.");
                return View(model);
            }

            user.PasswordHash = System.Web.Helpers.Crypto.HashPassword(model.NewPassword);
            db.Entry(user).State = EntityState.Modified;
            db.SaveChanges();

            TempData["Message"] = "Đổi mật khẩu thành công!";
            return RedirectToAction("ChangePassword");
        }

        // ==========================================
        // PHẦN 4: YÊU CẦU HOÀN HÀNG (RETURN/REFUND)
        // ==========================================

        public ActionResult RequestReturn(int id)
        {
            var order = db.Orders.Find(id);
            int currentUserId = GetCurrentUserId();

            // 1. Kiểm tra tồn tại và chính chủ
            if (order == null || order.UserId != currentUserId)
            {
                return HttpNotFound();
            }

            // 2. Kiểm tra trạng thái đơn hàng (Cho phép: "3", "completed", "paid", "giao thành công")
            string currentStatus = order.Status != null ? order.Status.ToString().ToLower() : "";
            bool isCompleted = currentStatus == "3" ||
                               currentStatus == "completed" ||
                               currentStatus == "paid" ||
                               currentStatus == "giao thành công";

            if (!isCompleted)
            {
                TempData["Error"] = "Đơn hàng chưa hoàn thành, không thể yêu cầu hoàn trả.";
                // Quay về Lịch sử đơn hàng
                return RedirectToAction("History", "Order");
            }

            // 3. Kiểm tra đã yêu cầu chưa
            if (order.ReturnStatus > 0)
            {
                TempData["Error"] = "Đơn hàng này đang trong quá trình xử lý hoàn trả.";
                return RedirectToAction("History", "Order");
            }

            return View(order);
        }

        // POST: Xử lý submit hoàn hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SubmitReturnRequest(int OrderId, string Reason, HttpPostedFileBase ImageFile)
        {
            var order = db.Orders.Find(OrderId);

            if (order != null && order.UserId == GetCurrentUserId())
            {
                // 1. Cập nhật thông tin hoàn trả vào đơn hàng
                order.ReturnReason = Reason;
                order.ReturnRequestDate = DateTime.Now;

                // Xử lý upload ảnh minh chứng
                if (ImageFile != null && ImageFile.ContentLength > 0)
                {
                    string fileName = "Return_" + OrderId + "_" + DateTime.Now.Ticks + Path.GetExtension(ImageFile.FileName);
                    string uploadPath = Server.MapPath("~/Content/images/returns/");

                    if (!Directory.Exists(uploadPath)) Directory.CreateDirectory(uploadPath);

                    string fullPath = Path.Combine(uploadPath, fileName);
                    ImageFile.SaveAs(fullPath);

                    order.ReturnImage = "/Content/images/returns/" + fileName;
                }

                order.ReturnStatus = 1; // 1: Đang yêu cầu

                // 2. [MỚI] TẠO TICKET HỖ TRỢ TỰ ĐỘNG CHO ADMIN
                var user = db.Users.Find(order.UserId);
                if (user != null)
                {
                    var contact = new Contact
                    {
                        UserId = order.UserId,
                        FullName = user.FirstName + " " + user.LastName,
                        Email = user.Email,
                        Phone = user.PhoneNumber ?? "",
                        // Tiêu đề đặc biệt để Admin dễ nhận biết
                        Message = $"[YÊU CẦU HOÀN ĐƠN #{OrderId}]\n\nLý do khách báo: {Reason}\n\n(Hệ thống tự động tạo phiếu này khi khách gửi yêu cầu hoàn hàng)",
                        CreatedAt = DateTime.Now,
                        IsRead = false,
                        Status = 0 // Mới
                    };
                    db.Contacts.Add(contact);
                }
                // ---------------------------------------------

                db.SaveChanges();
                TempData["Message"] = "Đã gửi yêu cầu hoàn hàng! Hệ thống đã tạo phiếu hỗ trợ để Admin xử lý.";
            }
            else
            {
                TempData["Error"] = "Có lỗi xảy ra hoặc đơn hàng không tồn tại.";
            }

            // Chuyển về Order/History sau khi gửi thành công
            return RedirectToAction("History", "Order");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}