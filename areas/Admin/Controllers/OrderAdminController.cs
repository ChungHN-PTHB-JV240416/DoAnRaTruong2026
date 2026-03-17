using System.Linq;
using System.Web.Mvc;
using System.Data.Entity;
using PhoneStore_New.Areas.Admin.Models.ViewModels;
using PhoneStore_New.Models;
using System;
using PhoneStore_New.Models.ViewModels;

namespace PhoneStore_New.Areas.Admin.Controllers
{
    [Authorize(Roles = "admin")]
    public class OrderAdminController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        // [MỚI] Helper để lấy ID Admin đang đăng nhập (Dùng cho bảng StockTransactions)
        private int GetCurrentUserId()
        {
            if (Session["UserId"] != null) return (int)Session["UserId"];

            string currentUserName = User.Identity.Name;
            if (!string.IsNullOrEmpty(currentUserName))
            {
                var user = db.Users.FirstOrDefault(u => u.Username == currentUserName);
                if (user != null) return user.UserId;
            }
            // Fallback: Lấy user đầu tiên nếu không tìm thấy (tránh lỗi FK)
            var anyUser = db.Users.OrderBy(u => u.UserId).FirstOrDefault();
            return anyUser != null ? anyUser.UserId : 0;
        }

        // GET: Admin/Order/Index
        public ActionResult Index(string message, string searchKeyword)
        {
            var query = db.Orders.Include(o => o.User).AsQueryable();

            if (!string.IsNullOrEmpty(searchKeyword))
            {
                string kw = searchKeyword.ToLower();
                int searchId = 0;
                bool isId = int.TryParse(searchKeyword, out searchId);

                query = query.Where(o =>
                    (isId && o.OrderId == searchId) ||
                    o.User.FirstName.ToLower().Contains(kw) ||
                    o.User.LastName.ToLower().Contains(kw) ||
                    o.User.Username.ToLower().Contains(kw)
                );
            }

            var orders = query
                            .OrderByDescending(o => o.OrderDate)
                            .Select(o => new OrderAdminViewModel
                            {
                                OrderId = o.OrderId,
                                OrderDate = o.OrderDate,
                                TotalAmount = o.TotalAmount,
                                Status = o.Status,
                                PaymentMethod = o.PaymentMethod,
                                CustomerName = o.User.FirstName + " " + o.User.LastName,
                                Username = o.User.Username,
                                ReturnStatus = o.ReturnStatus
                            })
                            .ToList();

            int pendingReturns = db.Orders.Count(o => o.ReturnStatus == 2);
            ViewBag.PendingReturnCount = pendingReturns;
            ViewBag.CurrentSearch = searchKeyword;

            var viewModel = new OrderAdminListViewModel
            {
                Orders = orders,
                Message = (TempData["Message"] as string) ?? message
            };

            return View(viewModel);
        }

        // GET: Admin/Order/Detail/5
        public ActionResult Detail(int id)
        {
            var order = db.Orders
                          .Include(o => o.User)
                          .Include(o => o.OrderItems.Select(oi => oi.Product))
                          .FirstOrDefault(o => o.OrderId == id);

            if (order == null)
            {
                TempData["Message"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("Index");
            }

            return View(order);
        }

        // =========================================================
        // [BỔ SUNG] ACTION XEM HÓA ĐƠN ĐỂ IN
        // =========================================================
        public ActionResult PrintInvoice(int id)
        {
            var order = db.Orders
                          .Include(o => o.User)
                          .Include(o => o.OrderItems.Select(oi => oi.Product))
                          .FirstOrDefault(o => o.OrderId == id);

            if (order == null)
            {
                return HttpNotFound();
            }

            return View(order);
        }

        // POST: Admin/Order/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateStatus(int order_id, string status)
        {
            var order = db.Orders.Find(order_id);

            if (order != null)
            {
                string oldStatus = order.Status;
                order.Status = status;
                db.Entry(order).State = EntityState.Modified;

                // [CASE 1] ADMIN HỦY ĐƠN
                if (status == "cancelled" && oldStatus != "cancelled")
                {
                    // 1. Hoàn kho + Ghi Log + Ghi StockTransaction
                    RestockAndLog(order, "Hủy đơn hàng (Admin)");

                    // 2. Đóng phiếu
                    CloseTicketByOrderId(order.OrderId);
                }

                // Xử lý VIP
                if (status == "completed")
                {
                    var userId = order.UserId;
                    var userToUpdate = db.Users.Find(userId);

                    if (userToUpdate != null && userToUpdate.user_type != "vip")
                    {
                        var today = DateTime.Now;
                        var firstDayOfMonth = new DateTime(today.Year, today.Month, 1);
                        var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

                        decimal totalSpentInMonth = db.Orders
                            .Where(o => o.UserId == userId &&
                                        o.Status == "completed" &&
                                        o.OrderDate >= firstDayOfMonth &&
                                        o.OrderDate <= lastDayOfMonth)
                            .Select(o => (decimal?)o.TotalAmount)
                            .Sum() ?? 0m;

                        if (totalSpentInMonth >= 100000000m)
                        {
                            userToUpdate.user_type = "vip";
                            userToUpdate.vip_expiry_date = DateTime.Now.AddMonths(1);
                            db.Entry(userToUpdate).State = EntityState.Modified;
                        }
                    }
                }

                try
                {
                    db.SaveChanges();
                    TempData["Message"] = $"Trạng thái đơn hàng #{order_id} đã được cập nhật thành công.";
                }
                catch (Exception ex)
                {
                    TempData["Message"] = "Có lỗi xảy ra khi lưu: " + ex.Message;
                }
            }

            return RedirectToAction("Index");
        }

        // --- CÁC HÀM XỬ LÝ HOÀN HÀNG ---

        public ActionResult ApproveReturn(int id)
        {
            var order = db.Orders.Find(id);
            if (order != null && order.ReturnStatus == 1)
            {
                order.ReturnStatus = 2; // Chờ hàng về

                var ticket = GetTicketByOrder(id);
                if (ticket != null)
                {
                    db.ContactReplies.Add(new ContactReply
                    {
                        ContactId = ticket.Id,
                        IsAdmin = true,
                        CreatedAt = DateTime.Now,
                        Message = "✅ Yêu cầu hoàn trả đã được CHẤP NHẬN. Vui lòng gửi hàng về Shop."
                    });
                    ticket.Status = 1;
                    ticket.IsRead = true;
                }

                db.SaveChanges();
                TempData["Message"] = "Đã duyệt yêu cầu và gửi địa chỉ kho cho khách hàng.";
            }
            return RedirectToAction("Detail", new { id = id });
        }

        public ActionResult RejectReturn(int id)
        {
            var order = db.Orders.Find(id);
            if (order != null && order.ReturnStatus == 1)
            {
                order.ReturnStatus = -1; // Từ chối

                var ticket = GetTicketByOrder(id);
                if (ticket != null)
                {
                    db.ContactReplies.Add(new ContactReply
                    {
                        ContactId = ticket.Id,
                        IsAdmin = true,
                        CreatedAt = DateTime.Now,
                        Message = "❌ Yêu cầu hoàn trả bị TỪ CHỐI."
                    });
                    ticket.Status = 2;
                    ticket.IsRead = true;
                }

                db.SaveChanges();
                TempData["Message"] = "Đã từ chối yêu cầu hoàn hàng.";
            }
            return RedirectToAction("Detail", new { id = id });
        }

        // [CASE 3] XÁC NHẬN HOÀN TIỀN
        public ActionResult ConfirmRefund(int id)
        {
            var order = db.Orders.Find(id);
            if (order != null && order.ReturnStatus == 2)
            {
                // 1. Hoàn kho + Ghi Log + Ghi StockTransaction
                RestockAndLog(order, "Nhập kho (Hoàn trả)");

                order.ReturnStatus = 4; // Hoàn tiền thành công

                // 2. Đóng phiếu
                var ticket = GetTicketByOrder(id);
                if (ticket != null)
                {
                    db.ContactReplies.Add(new ContactReply
                    {
                        ContactId = ticket.Id,
                        IsAdmin = true,
                        CreatedAt = DateTime.Now,
                        Message = "💰 Đã hoàn tiền thành công! Cảm ơn quý khách."
                    });
                    ticket.Status = 2;
                    ticket.IsRead = true;
                }

                db.SaveChanges();
                TempData["Message"] = "Đã xác nhận nhận hàng, hoàn tiền và nhập lại kho thành công!";
            }
            return RedirectToAction("Detail", new { id = id });
        }

        // =========================================================
        // CÁC HÀM HELPERS
        // =========================================================

        /// <summary>
        /// Hàm thực hiện: Cộng kho + Ghi ProductLogs + Ghi StockTransactions
        /// </summary>
        private void RestockAndLog(Order order, string actionType)
        {
            var customerUsername = order.User != null ? order.User.Username : "Khách vãng lai";
            string adminName = User.Identity.Name ?? "Admin";
            int adminId = GetCurrentUserId(); // Lấy ID admin để ghi vào StockTrans

            foreach (var item in order.OrderItems)
            {
                var product = db.Products.Find(item.ProductId);
                if (product != null)
                {
                    // 1. Cộng tồn kho
                    product.StockQuantity = product.StockQuantity + item.Quantity;

                    // 2. Ghi nhật ký text (ProductLogs)
                    var log = new ProductLog
                    {
                        ProductId = product.ProductId,
                        ActionType = actionType,
                        LogDescription = $"[{customerUsername}] hoàn đơn - Đơn hàng #{order.OrderId}",
                        UpdatedBy = adminName,
                        CreatedAt = DateTime.Now
                    };
                    db.ProductLogs.Add(log);

                    // 3. [MỚI] Ghi lịch sử giao dịch kho (StockTransactions)
                    // Để nó hiện lên ở trang Details/Edit sản phẩm
                    var trans = new StockTransaction
                    {
                        ProductId = product.ProductId,
                        SupplierId = null, // Hoàn trả không có NCC
                        UserId = adminId,  // Admin là người thực hiện nhập lại
                        Quantity = item.Quantity,
                        Type = 1, // 1 = Nhập (Tăng kho)
                        Note = $"[{customerUsername}] hoàn đơn #{order.OrderId}",
                        CreatedAt = DateTime.Now
                    };
                    db.StockTransactions.Add(trans);
                }
            }
        }

        private Contact GetTicketByOrder(int orderId)
        {
            string tag = "#" + orderId;
            return db.Contacts.FirstOrDefault(c => c.Message.Contains(tag));
        }

        private void CloseTicketByOrderId(int orderId)
        {
            var ticket = GetTicketByOrder(orderId);
            if (ticket != null)
            {
                ticket.Status = 2; // 2 = Đã đóng
                ticket.IsRead = true;
            }
        }
    }
}