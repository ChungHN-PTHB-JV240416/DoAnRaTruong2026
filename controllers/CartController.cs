using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using PhoneStore_New.Models;
using PhoneStore_New.Models.ViewModels;

namespace PhoneStore_New.Controllers
{
    public class CartController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        // Helper lấy User ID hiện tại (kể cả khi mất Session)
        private int? GetCurrentUserId()
        {
            if (Session["UserId"] != null && int.TryParse(Session["UserId"].ToString(), out int uid)) return uid;

            // Fallback: Nếu Session mất nhưng Cookie Auth vẫn còn
            if (User.Identity.IsAuthenticated)
            {
                var user = db.Users.FirstOrDefault(u => u.Username == User.Identity.Name);
                if (user != null) return user.UserId;
            }
            return null;
        }

        // =========================================================
        // HÀM LẤY GIỎ HÀNG (ĐÃ SỬA LỖI ?? 1)
        // =========================================================
        private List<CartItem> GetSessionCart()
        {
            var cart = Session["Cart"] as List<CartItem>;

            // Nếu Session chưa có hoặc rỗng
            if (cart == null)
            {
                cart = new List<CartItem>();

                // KIỂM TRA: Nếu người dùng đã đăng nhập -> Lấy lại giỏ hàng từ Database
                var userId = GetCurrentUserId();
                if (userId != null)
                {
                    var dbItems = db.Carts.Where(c => c.UserId == userId).ToList();

                    if (dbItems.Any())
                    {
                        // Xác định xem user có phải VIP không để tính lại giá
                        bool isVip = false;
                        var user = db.Users.Find(userId);
                        if (user != null && user.user_type == "vip") isVip = true;

                        foreach (var item in dbItems)
                        {
                            var product = db.Products.Find(item.ProductId);
                            if (product != null)
                            {
                                // Tính toán lại giá (để đảm bảo giá cập nhật mới nhất)
                                decimal finalPrice = product.Price * (1m - (product.DiscountPercentage ?? 0) / 100m);
                                if (isVip && product.vip_price.HasValue && product.vip_price < product.Price)
                                {
                                    finalPrice = product.vip_price.Value;
                                }

                                cart.Add(new CartItem
                                {
                                    ProductId = item.ProductId,
                                    Name = product.Name,
                                    Price = finalPrice,
                                    ImageUrl = product.ImageUrl,
                                    // SỬA Ở ĐÂY: Xóa "?? 1" vì item.Quantity trong DB là int (không null)
                                    Quantity = item.Quantity
                                });
                            }
                        }
                    }
                }

                // Lưu ngược lại vào Session
                Session["Cart"] = cart;
            }

            return cart;
        }

        // Helper đồng bộ DB (Lưu giỏ hàng vào Database)
        private void SyncToDb(int productId, int quantity)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return;

            var dbItem = db.Carts.FirstOrDefault(c => c.UserId == userId && c.ProductId == productId);
            if (quantity <= 0)
            {
                if (dbItem != null) db.Carts.Remove(dbItem);
            }
            else
            {
                if (dbItem != null) dbItem.Quantity = quantity;
                else db.Carts.Add(new Cart { UserId = userId.Value, ProductId = productId, Quantity = quantity, CreatedAt = DateTime.Now });
            }
            db.SaveChanges();
        }

        // GET: /Cart/Index
        public ActionResult Index()
        {
            var cart = GetSessionCart();
            return View(cart);
        }

        [HttpPost]
        public ActionResult AddToCart(int productId, int quantity = 1)
        {
            var product = db.Products.Find(productId);
            if (product == null) return Redirect(Request.UrlReferrer?.ToString() ?? "/");

            // Tính giá
            bool isVip = Session["UserType"] != null && "vip".Equals(Session["UserType"].ToString(), StringComparison.OrdinalIgnoreCase);
            // Nếu Session chưa có UserType (do mới login lại), check lại DB cho chắc
            if (User.Identity.IsAuthenticated && Session["UserType"] == null)
            {
                var uid = GetCurrentUserId();
                if (uid != null)
                {
                    var u = db.Users.Find(uid);
                    if (u != null && u.user_type == "vip") isVip = true;
                }
            }

            decimal finalPrice = product.Price * (1m - (product.DiscountPercentage ?? 0) / 100m);
            if (isVip && product.vip_price.HasValue && product.vip_price < product.Price) finalPrice = product.vip_price.Value;

            var cart = GetSessionCart();
            var item = cart.FirstOrDefault(i => i.ProductId == productId);
            int newQty = quantity;

            if (item != null)
            {
                item.Quantity += quantity;
                item.Price = finalPrice; // Cập nhật giá mới nhất
                newQty = item.Quantity;
            }
            else
            {
                cart.Add(new CartItem { ProductId = productId, Name = product.Name, Price = finalPrice, ImageUrl = product.ImageUrl, Quantity = quantity });
            }
            Session["Cart"] = cart;
            SyncToDb(productId, newQty);

            TempData["Message"] = "Đã thêm vào giỏ hàng!";
            if (Request.UrlReferrer != null && !Request.UrlReferrer.ToString().Contains("Cart"))
                return Redirect(Request.UrlReferrer.ToString());

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateQuantity(int productId, int quantity)
        {
            var cart = GetSessionCart();
            var item = cart.FirstOrDefault(i => i.ProductId == productId);
            if (item != null)
            {
                if (quantity > 0) item.Quantity = quantity; else cart.Remove(item);
                Session["Cart"] = cart;
                SyncToDb(productId, quantity);
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RemoveItem(int productId)
        {
            var cart = GetSessionCart();
            var item = cart.FirstOrDefault(i => i.ProductId == productId);
            if (item != null)
            {
                cart.Remove(item);
                Session["Cart"] = cart;
                SyncToDb(productId, 0);
            }
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing) { if (disposing) db.Dispose(); base.Dispose(disposing); }
    }
}