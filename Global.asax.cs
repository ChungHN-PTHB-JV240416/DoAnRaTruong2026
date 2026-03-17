using PhoneStore_New.Models;
using System;
using System.Linq;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using System.Web.Security;

namespace PhoneStore_New
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            RouteConfig.RegisterRoutes(RouteTable.Routes);
        }

        // 1. ĐIỀU HƯỚNG BẢO MẬT: Đá về Login Admin nếu chưa đăng nhập
        protected void Application_AuthenticateRequest(object sender, EventArgs e)
        {
            if (!Request.IsAuthenticated)
            {
                string path = Request.Path.ToLower();
                if (path.StartsWith("/admin") && !path.Contains("/admin/login/adminlogin"))
                {
                    Response.Redirect("~/Admin/Login/AdminLogin?ReturnUrl=" + HttpUtility.UrlEncode(Request.RawUrl));
                }
            }
        }

        // 2. PHÂN QUYỀN: Cấp quyền Admin (Đã thêm xử lý chuỗi an toàn)
        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            var authCookie = HttpContext.Current.Request.Cookies[FormsAuthentication.FormsCookieName];
            if (authCookie != null)
            {
                try
                {
                    var authTicket = FormsAuthentication.Decrypt(authCookie.Value);
                    if (authTicket != null && !authTicket.Expired)
                    {
                        string username = authTicket.Name;

                        if (!string.IsNullOrEmpty(username))
                        {
                            using (var db = new PhoneStoreDBEntities())
                            {
                                var userFromDb = db.Users.FirstOrDefault(u => u.Username == username);
                                if (userFromDb != null)
                                {
                                    // Xử lý chuỗi an toàn: về chữ thường + xóa khoảng trắng
                                    string type = (userFromDb.user_type ?? "").Trim().ToLower();

                                    // Nếu là "admin" -> Cấp quyền admin
                                    // Nếu không -> Cấp quyền user
                                    string[] roles = (type == "admin") ? new[] { "admin" } : new[] { "user" };

                                    HttpContext.Current.User = new GenericPrincipal(new GenericIdentity(username), roles);
                                }
                            }
                        }
                    }
                }
                catch { /* Bỏ qua lỗi */ }
            }
        }
    }
}