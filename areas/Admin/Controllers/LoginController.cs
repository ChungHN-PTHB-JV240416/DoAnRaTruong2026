using System;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using PhoneStore_New.Models;
using PhoneStore_New.Models.ViewModels;

namespace PhoneStore_New.Areas.Admin.Controllers
{
    public class LoginController : Controller
    {
        // Khai báo kết nối CSDL
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        // ==========================================
        // GET: Hiển thị form đăng nhập Admin
        // ==========================================
        [AllowAnonymous]
        public ActionResult AdminLogin(string returnUrl)
        {
            // Kiểm tra nếu đã có phiên đăng nhập
            if (User.Identity.IsAuthenticated)
            {
                var username = User.Identity.Name;
                // Kiểm tra xem user này có phải là Admin "xịn" trong DB không
                var admin = db.Users.FirstOrDefault(u => u.Username == username && u.user_type == "admin");

                if (admin != null)
                {
                    // Nếu đúng là Admin -> Vào thẳng Dashboard
                    return RedirectToAction("Index", "Admin", new { area = "Admin" });
                }
                else
                {
                    // Nếu đã đăng nhập nhưng là User thường -> Đăng xuất ngay lập tức
                    FormsAuthentication.SignOut();
                    Session.Abandon();
                }
            }

            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // ==========================================
        // POST: Xử lý nút Đăng nhập Admin
        // ==========================================
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult AdminLogin(LoginViewModel model, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                // 1. Tìm tài khoản trong DB theo Username
                var adminUser = db.Users.FirstOrDefault(u => u.Username == model.Username);

                bool isValid = false;

                // 2. Chỉ xử lý nếu user tồn tại VÀ user_type là "admin"
                if (adminUser != null && adminUser.user_type == "admin")
                {
                    // Case A: Mật khẩu thường (cho dữ liệu cũ/test)
                    if (adminUser.PasswordHash == model.Password)
                    {
                        isValid = true;
                    }
                    // Case B: Mật khẩu mã hóa (Hash)
                    else
                    {
                        try
                        {
                            if (System.Web.Helpers.Crypto.VerifyHashedPassword(adminUser.PasswordHash, model.Password))
                            {
                                isValid = true;
                            }
                        }
                        catch { /* Bỏ qua lỗi format hash */ }
                    }
                }

                // 3. Nếu thông tin đúng -> Cấp quyền
                if (isValid && adminUser != null)
                {
                    // [QUAN TRỌNG] Lưu USERNAME vào Cookie để khớp với Global.asax
                    FormsAuthentication.SetAuthCookie(adminUser.Username, false);

                    // Lưu thông tin vào Session
                    Session["UserId"] = adminUser.UserId;
                    Session["UserType"] = adminUser.user_type;
                    Session["FullName"] = adminUser.FirstName + " " + adminUser.LastName;
                    Session["AvatarUrl"] = adminUser.AvatarUrl;

                    // Điều hướng
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }
                    else
                    {
                        // Mặc định vào Dashboard
                        return RedirectToAction("Index", "Admin", new { area = "Admin" });
                    }
                }
                else
                {
                    ModelState.AddModelError("", "Đăng nhập thất bại! Sai mật khẩu hoặc bạn không có quyền Admin.");
                }
            }

            // Nếu lỗi thì trả về View để nhập lại
            return View(model);
        }

        // ==========================================
        // Đăng xuất (Dành riêng cho Admin)
        // ==========================================
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            Session.Clear();
            Session.Abandon();

            // Xóa cookie session thủ công
            if (Response.Cookies["ASP.NET_SessionId"] != null)
            {
                Response.Cookies["ASP.NET_SessionId"].Expires = DateTime.Now.AddYears(-1);
            }

            // Quay về trang login Admin
            return RedirectToAction("AdminLogin");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}