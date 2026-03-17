using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using PhoneStore_New.Models;
using PhoneStore_New.Models.ViewModels;
using System.Configuration;

namespace PhoneStore_New.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        private int GetCurrentUserId()
        {
            if (Session["UserId"] != null) return Convert.ToInt32(Session["UserId"]);

            if (User.Identity.IsAuthenticated)
            {
                int uid;
                if (int.TryParse(User.Identity.Name, out uid)) return uid;
                var user = db.Users.FirstOrDefault(u => u.Username == User.Identity.Name);
                if (user != null) return user.UserId;
            }
            return 0;
        }

        // 1. Lịch sử đơn hàng
        public ActionResult History(string message)
        {
            var userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Index", "Login");

            var orders = db.Orders
                            .Where(o => o.UserId == userId)
                            .OrderByDescending(o => o.OrderDate)
                            .Select(o => new OrderHistoryItemViewModel
                            {
                                OrderId = o.OrderId,
                                OrderDate = o.OrderDate,
                                TotalAmount = o.TotalAmount,
                                Status = o.Status,
                                ReturnStatus = o.ReturnStatus
                            })
                            .ToList();
            var viewModel = new OrderHistoryViewModel { Orders = orders, Message = (TempData["Message"] as string) ?? message };
            return View(viewModel);
        }

        // 2. Chi tiết đơn hàng
        public ActionResult Detail(int? id)
        {
            if (id == null)
            {
                TempData["Message"] = "Lỗi: ID đơn hàng không hợp lệ.";
                return RedirectToAction("History");
            }

            var userId = GetCurrentUserId();
            var order = db.Orders
                          .Include(o => o.OrderItems.Select(oi => oi.Product))
                          .FirstOrDefault(o => o.OrderId == id.Value && o.UserId == userId);

            if (order == null) return HttpNotFound();

            var viewModel = new OrderDetailViewModel
            {
                OrderId = order.OrderId,
                OrderDate = order.OrderDate,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                ReturnStatus = order.ReturnStatus,
                ShippingAddress = order.ShippingAddress,
                PaymentMethod = order.PaymentMethod,
                Items = order.OrderItems.Select(oi => new OrderItemDetailViewModel
                {
                    ProductName = oi.Product?.Name ?? "[Sản phẩm đã bị xóa]",
                    Quantity = oi.Quantity,
                    PriceAtOrder = oi.PriceAtOrder
                }).ToList()
            };

            return View(viewModel);
        }

        // 3a. Hủy đơn hàng (Logic cũ - Hủy trực tiếp nếu pending)
        public ActionResult Cancel(int id)
        {
            var userId = GetCurrentUserId();
            var order = db.Orders.Include(o => o.User).FirstOrDefault(o => o.OrderId == id && o.UserId == userId);

            if (order != null && order.Status == "pending")
            {
                string customerUsername = order.User != null ? order.User.Username : "Khách hàng";

                // [RESTOCK] Hoàn lại tồn kho + Ghi Log
                foreach (var item in order.OrderItems)
                {
                    var product = db.Products.Find(item.ProductId);
                    if (product != null)
                    {
                        // 1. Cộng kho
                        product.StockQuantity = product.StockQuantity + item.Quantity;

                        // 2. Ghi ProductLogs
                        var log = new ProductLog
                        {
                            ProductId = product.ProductId,
                            ActionType = "Nhập (Khách hủy đơn)",
                            LogDescription = $"[{customerUsername}] hoàn đơn (Tự hủy) - Đơn hàng #{id}",
                            UpdatedBy = customerUsername,
                            CreatedAt = DateTime.Now
                        };
                        db.ProductLogs.Add(log);

                        // 3. [MỚI] Ghi StockTransactions (Lịch sử kho)
                        var trans = new StockTransaction
                        {
                            ProductId = product.ProductId,
                            SupplierId = null,
                            UserId = userId, // Khách hàng là người thực hiện
                            Quantity = item.Quantity,
                            Type = 1, // Nhập
                            Note = $"Khách tự hủy đơn #{id}",
                            CreatedAt = DateTime.Now
                        };
                        db.StockTransactions.Add(trans);
                    }
                }

                order.Status = "cancelled";
                db.Entry(order).State = EntityState.Modified;
                db.SaveChanges();
                TempData["Message"] = $"Đơn hàng #{id} đã được hủy thành công.";
            }
            else
            {
                TempData["Message"] = "Không thể hủy đơn hàng này.";
            }
            return RedirectToAction("History");
        }

        // 3b. GỬI YÊU CẦU HỦY ĐƠN (Logic mới - dùng Modal)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RequestCancelOrder(int orderId, string reason)
        {
            var userId = GetCurrentUserId();
            var order = db.Orders.FirstOrDefault(o => o.OrderId == orderId && o.UserId == userId);

            if (order == null)
            {
                TempData["Message"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("History");
            }

            string st = order.Status ?? "";
            if (st == "shipping" || st == "2" || st == "completed" || st == "3" || st == "cancelled" || st == "4")
            {
                TempData["Message"] = "Đơn hàng đang giao hoặc đã hoàn tất, không thể hủy.";
            }
            else if (st == "5")
            {
                TempData["Message"] = "Bạn đã gửi yêu cầu hủy rồi.";
            }
            else
            {
                order.Status = "5";
                order.UserCancelReason = reason;

                var contactTicket = new Contact
                {
                    UserId = userId,
                    Message = $"[YÊU CẦU HỦY ĐƠN HÀNG #{orderId}]\n--------------------\nLý do: {reason}",
                    CreatedAt = DateTime.Now,
                    Status = 0,
                    IsRead = false
                };
                db.Contacts.Add(contactTicket);

                db.SaveChanges();
                TempData["Message"] = "Đã gửi yêu cầu hủy thành công. Vui lòng chờ Admin xác nhận.";
            }

            return RedirectToAction("Detail", new { id = orderId });
        }

        // 4. Update Payment & VNPAY
        [HttpPost]
        public ActionResult UpdatePaymentMethod(int orderId, string paymentMethod)
        {
            var userId = GetCurrentUserId();
            var order = db.Orders.FirstOrDefault(o => o.OrderId == orderId && o.UserId == userId);

            if (order == null || order.Status != "pending")
            {
                TempData["Message"] = "Không thể cập nhật đơn hàng này.";
                return RedirectToAction("Detail", new { id = orderId });
            }

            order.PaymentMethod = paymentMethod;
            db.SaveChanges();

            if (paymentMethod == "vnpay")
            {
                return RedirectToAction("PayWithVnpay", new { id = orderId });
            }
            else
            {
                Session.Remove("Cart");
                Session.Remove("VoucherCode");
                Session.Remove("DiscountAmount");
                TempData["Message"] = "Đã chuyển sang thanh toán tiền mặt (COD). Đơn hàng đã được xác nhận.";
                return RedirectToAction("Detail", new { id = orderId });
            }
        }

        public ActionResult PayWithVnpay(int id)
        {
            var userId = GetCurrentUserId();
            var order = db.Orders.FirstOrDefault(o => o.OrderId == id && o.UserId == userId);

            if (order == null || order.Status == "paid" || order.Status == "cancelled")
                return RedirectToAction("Detail", new { id = id });

            string vnp_Url = ConfigurationManager.AppSettings["VnpayUrl"];
            string vnp_TmnCode = ConfigurationManager.AppSettings["VnpayTmnCode"];
            string vnp_HashSecret = ConfigurationManager.AppSettings["VnpayHashSecret"];
            string vnp_Returnurl = ConfigurationManager.AppSettings["VnpayReturnUrl"];

            if (string.IsNullOrEmpty(vnp_TmnCode) || string.IsNullOrEmpty(vnp_HashSecret))
            {
                TempData["Message"] = "Lỗi cấu hình VNPAY.";
                return RedirectToAction("Detail", new { id = id });
            }

            VnPayLibrary vnpay = new VnPayLibrary();
            vnpay.AddRequestData("vnp_Version", "2.1.0");
            vnpay.AddRequestData("vnp_Command", "pay");
            vnpay.AddRequestData("vnp_TmnCode", vnp_TmnCode);

            long amount = (long)(order.TotalAmount * 100);
            vnpay.AddRequestData("vnp_Amount", amount.ToString());
            vnpay.AddRequestData("vnp_CreateDate", DateTime.Now.ToString("yyyyMMddHHmmss"));
            vnpay.AddRequestData("vnp_CurrCode", "VND");
            vnpay.AddRequestData("vnp_IpAddr", "127.0.0.1");
            vnpay.AddRequestData("vnp_Locale", "vn");
            vnpay.AddRequestData("vnp_OrderInfo", "Thanhtoandonhang" + order.OrderId);
            vnpay.AddRequestData("vnp_OrderType", "other");
            vnpay.AddRequestData("vnp_ReturnUrl", vnp_Returnurl);
            vnpay.AddRequestData("vnp_TxnRef", order.OrderId.ToString());

            string paymentUrl = vnpay.CreateRequestUrl(vnp_Url, vnp_HashSecret);
            return Redirect(paymentUrl);
        }

        [AllowAnonymous]
        public ActionResult PaymentCallback()
        {
            if (Request.QueryString.Count > 0)
            {
                string vnp_HashSecret = ConfigurationManager.AppSettings["VnpayHashSecret"];
                var vnpayData = Request.QueryString;
                VnPayLibrary vnpay = new VnPayLibrary();

                foreach (string s in vnpayData)
                {
                    if (!string.IsNullOrEmpty(s) && s.StartsWith("vnp_"))
                    {
                        vnpay.AddResponseData(s, vnpayData[s]);
                    }
                }

                string vnp_SecureHash = Request.QueryString["vnp_SecureHash"];
                bool checkSignature = vnpay.ValidateSignature(vnp_SecureHash, vnp_HashSecret);

                if (checkSignature)
                {
                    string vnp_ResponseCode = vnpay.GetResponseData("vnp_ResponseCode");
                    string vnp_TxnRef = vnpay.GetResponseData("vnp_TxnRef");
                    int orderId = int.Parse(vnp_TxnRef);

                    if (vnp_ResponseCode == "00")
                    {
                        var order = db.Orders.Find(orderId);
                        if (order != null)
                        {
                            order.Status = "paid";
                            db.SaveChanges();
                            Session.Remove("Cart");
                            Session.Remove("VoucherCode");
                            Session.Remove("DiscountAmount");
                            TempData["Message"] = "Thanh toán VNPAY thành công!";
                        }
                    }
                    else
                    {
                        TempData["Message"] = "Thanh toán thất bại. Mã lỗi: " + vnp_ResponseCode;
                    }
                    return RedirectToAction("Detail", "Order", new { id = orderId });
                }
                else
                {
                    TempData["Message"] = "Lỗi bảo mật: Chữ ký VNPAY không hợp lệ.";
                }
            }
            return RedirectToAction("Index", "Home");
        }

        // =========================================================
        // [CẬP NHẬT MỚI] ACTION IN HÓA ĐƠN CHO CẢ ADMIN VÀ USER
        // =========================================================
        public ActionResult PrintInvoice(int id)
        {
            var order = db.Orders
                          .Include(o => o.User)
                          .Include(o => o.OrderItems.Select(oi => oi.Product))
                          .FirstOrDefault(o => o.OrderId == id);

            if (order == null) return HttpNotFound();

            // KIỂM TRA QUYỀN TRUY CẬP:
            // Chỉ Admin hoặc chính chủ nhân đơn hàng mới được xem hóa đơn
            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("admin");

            if (!isAdmin && order.UserId != currentUserId)
            {
                return new HttpStatusCodeResult(System.Net.HttpStatusCode.Forbidden, "Bạn không có quyền truy cập hóa đơn này.");
            }

            return View(order);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}