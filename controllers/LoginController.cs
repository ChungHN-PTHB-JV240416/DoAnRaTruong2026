using PhoneStore_New.Models;
using PhoneStore_New.Models.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;

namespace PhoneStore_New.Controllers
{
    public class LoginController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();
        private const string DEFAULT_BACKGROUND_URL = "~/Content/images/autoimage.jpg";

        // ==========================================
        // 1. ĐĂNG NHẬP (LOGIN)
        // ==========================================

        // GET: /Login/Index
        [AllowAnonymous]
        public ActionResult Index(string message, string returnUrl)
        {
            // Xóa sạch session/cookie cũ để tránh xung đột
            if (User.Identity.IsAuthenticated)
            {
                FormsAuthentication.SignOut();
                Session.Clear();
                Session.Abandon();
            }

            ViewBag.ReturnUrl = returnUrl;

            // Lấy ảnh nền
            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;

            ViewBag.Message = TempData["Message"] ?? message;
            return View();
        }

        // POST: /Login/Index
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult Index(LoginViewModel model, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                var user = db.Users.FirstOrDefault(u => u.Username == model.Username);

                // === [CHẶN ADMIN] Nếu là Admin thì báo lỗi, không cho vào ===
                if (user != null && user.user_type == "admin")
                {
                    ModelState.AddModelError("", "Tài khoản Quản trị viên không thể đăng nhập tại đây.");
                    ModelState.AddModelError("", "Vui lòng truy cập trang dành riêng cho Admin.");
                    ViewBag.ReturnUrl = returnUrl;

                    // Lấy lại ảnh nền để không bị mất khi load lại trang lỗi
                    var bg = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
                    ViewBag.BackgroundUrl = bg != null ? bg.SettingValue : DEFAULT_BACKGROUND_URL;

                    return View(model);
                }

                // Kiểm tra mật khẩu (Hỗ trợ cả Hash và Pass thường)
                bool isPasswordCorrect = false;
                if (user != null)
                {
                    if (user.PasswordHash == model.Password) isPasswordCorrect = true; // Pass thường
                    else
                    {
                        try
                        {
                            if (System.Web.Helpers.Crypto.VerifyHashedPassword(user.PasswordHash, model.Password)) isPasswordCorrect = true; // Pass Hash
                        }
                        catch { }
                    }
                }

                if (isPasswordCorrect)
                {
                    // [QUAN TRỌNG] Lưu USERNAME vào Cookie
                    FormsAuthentication.SetAuthCookie(user.Username, false);

                    // Lưu Session
                    Session["UserId"] = user.UserId;
                    Session["Username"] = user.Username;
                    Session["FirstName"] = user.FirstName;
                    Session["UserType"] = user.user_type;
                    Session["AvatarUrl"] = user.AvatarUrl;

                    // Logic Gộp Giỏ Hàng (Session -> DB)
                    try
                    {
                        var sessionCart = Session["Cart"] as List<ProductCardViewModel>;
                        if (sessionCart != null && sessionCart.Any())
                        {
                            foreach (var item in sessionCart)
                            {
                                var dbItem = db.Carts.FirstOrDefault(c => c.UserId == user.UserId && c.ProductId == item.ProductId);
                                if (dbItem == null)
                                {
                                    db.Carts.Add(new Cart { UserId = user.UserId, ProductId = item.ProductId, Quantity = item.StockQuantity, CreatedAt = DateTime.Now });
                                }
                                else
                                {
                                    dbItem.Quantity += item.StockQuantity;
                                }
                            }
                            db.SaveChanges();
                            Session.Remove("Cart");
                        }
                    }
                    catch { /* Bỏ qua lỗi giỏ hàng */ }

                    // Chuyển hướng
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }

                    return RedirectToAction("Index", "Home");
                }

                ModelState.AddModelError("", "Tên đăng nhập hoặc mật khẩu không chính xác.");
            }

            ViewBag.ReturnUrl = returnUrl;
            // Lấy lại ảnh nền khi login lỗi
            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;

            return View(model);
        }

        // ==========================================
        // 2. ĐĂNG KÝ (REGISTER)
        // ==========================================
        [AllowAnonymous]
        public ActionResult Register()
        {
            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (db.Users.Any(u => u.Username == model.Username || u.Email == model.Email))
                {
                    ModelState.AddModelError("", "Tên đăng nhập hoặc email đã tồn tại.");
                    // Lấy lại ảnh nền
                    var bg = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
                    ViewBag.BackgroundUrl = bg != null ? bg.SettingValue : DEFAULT_BACKGROUND_URL;
                    return View(model);
                }

                var newUser = new User
                {
                    Username = model.Username,
                    Email = model.Email,
                    FirstName = "New",
                    LastName = "User",
                    PasswordHash = System.Web.Helpers.Crypto.HashPassword(model.Password),
                    Role = "user",
                    user_type = "regular",
                    CreatedAt = DateTime.Now,
                    AvatarUrl = "~/Content/images/default-user.png"
                };

                db.Users.Add(newUser);
                db.SaveChanges();

                TempData["Message"] = "Đăng ký thành công! Bạn có thể đăng nhập ngay bây giờ.";
                return RedirectToAction("Index");
            }

            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;
            return View(model);
        }

        // ==========================================
        // 3. ĐĂNG XUẤT (LOGOUT) - ĐÃ FIX LỖI 404
        // ==========================================
        // Cho phép cả GET và POST
        [AcceptVerbs(HttpVerbs.Get | HttpVerbs.Post)]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            Session.Clear();
            Session.Abandon();

            if (Response.Cookies["ASP.NET_SessionId"] != null)
            {
                Response.Cookies["ASP.NET_SessionId"].Expires = DateTime.Now.AddYears(-1);
            }

            return RedirectToAction("Index", "Login");
        }

        // ==========================================
        // 4. QUÊN MẬT KHẨU
        // ==========================================
        [AllowAnonymous]
        public ActionResult ForgotPassword()
        {
            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult ForgotPassword(string email)
        {
            var bgSetting = db.Settings.FirstOrDefault(s => s.SettingKey == "background_image_url");
            ViewBag.BackgroundUrl = bgSetting != null ? bgSetting.SettingValue : DEFAULT_BACKGROUND_URL;

            var user = db.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                ViewBag.Error = "Email không tồn tại.";
                return View();
            }

            string newPass = Guid.NewGuid().ToString().Substring(0, 8);
            user.PasswordHash = System.Web.Helpers.Crypto.HashPassword(newPass);
            db.SaveChanges();

            ViewBag.Success = "Mật khẩu mới: " + newPass;
            return View();
        }

        // ==========================================
        // 5. ĐỔI MẬT KHẨU
        // ==========================================
        [Authorize]
        public ActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (Session["UserId"] == null) return RedirectToAction("Index");

            int userId = (int)Session["UserId"];
            var user = db.Users.Find(userId);

            if (!System.Web.Helpers.Crypto.VerifyHashedPassword(user.PasswordHash, model.OldPassword))
            {
                if (user.PasswordHash != model.OldPassword)
                {
                    ModelState.AddModelError("OldPassword", "Mật khẩu cũ không đúng.");
                    return View(model);
                }
            }

            user.PasswordHash = System.Web.Helpers.Crypto.HashPassword(model.NewPassword);
            db.SaveChanges();

            TempData["Message"] = "Đổi mật khẩu thành công!";
            return RedirectToAction("Index", "Home");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}