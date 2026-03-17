using System.Web.Mvc;

namespace PhoneStore_New.Areas.Admin
{
    public class AdminAreaRegistration : AreaRegistration
    {
        public override string AreaName
        {
            get
            {
                return "Admin";
            }
        }

        public override void RegisterArea(AreaRegistrationContext context)
        {
            context.MapRoute(
                "Admin_default",
                "Admin/{controller}/{action}/{id}",
                // Thêm dòng này: Mặc định controller là "Admin", action là "Index"
                new { controller = "Admin", action = "Index", id = UrlParameter.Optional },
                namespaces: new[] { "PhoneStore_New.Areas.Admin.Controllers" }
            );
        }
    }
}