using System.Linq;
using System.Web.Mvc;
using System.Data.Entity;
using PhoneStore_New.Areas.Admin.Models.ViewModels;
using PhoneStore_New.Models;
using System;
using System.Globalization;
using System.IO;
using OfficeOpenXml; // Yêu cầu cài đặt thư viện EPPlus từ NuGet

namespace PhoneStore_New.Areas.Admin.Controllers
{
    [Authorize(Roles = "admin")]
    public class ReportController : Controller
    {
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();

        public ActionResult Sales()
        {
            var reportData = db.OrderItems
                .Where(oi => oi.Order.Status == "completed")
                .GroupBy(oi => DbFunctions.TruncateTime(oi.Order.OrderDate))
                .Select(g => new
                {
                    OrderDay = g.Key.Value,
                    DailyRevenue = g.Sum(oi => oi.PriceAtOrder * oi.Quantity),
                    DailyCost = g.Sum(oi => (oi.Product.PurchasePrice ?? 0) * oi.Quantity)
                })
                .OrderByDescending(r => r.OrderDay)
                .ToList()
                .Select(r => new SalesReportItemViewModel
                {
                    OrderDay = r.OrderDay,
                    DailyRevenue = r.DailyRevenue,
                    DailyProfit = r.DailyRevenue - r.DailyCost
                })
                .ToList();

            var viewModel = new SalesReportViewModel
            {
                ReportItems = reportData,
                TotalRevenue = reportData.Sum(r => r.DailyRevenue),
                TotalProfit = reportData.Sum(r => r.DailyProfit)
            };

            return View(viewModel);
        }

        public ActionResult Bestsellers()
        {
            var bestsellers = db.OrderItems
                                .Include(oi => oi.Product)
                                .GroupBy(oi => oi.ProductId)
                                .Select(g => new BestsellerItemViewModel
                                {
                                    ProductId = g.Key,
                                    ProductName = g.Max(oi => oi.Product.Name),
                                    TotalSold = g.Sum(oi => oi.Quantity)
                                })
                                .OrderByDescending(r => r.TotalSold)
                                .Take(10)
                                .ToList();

            var viewModel = new BestsellerReportViewModel { Bestsellers = bestsellers };
            return View(viewModel);
        }

        // === SỬA ĐỔI QUAN TRỌNG: Sửa lại logic phân tích ngày tháng ===
        public ActionResult SalesDetail(string date)
        {
            DateTime reportDate;
            // Cố gắng chuyển đổi chuỗi ngày tháng theo định dạng chuẩn "yyyy-MM-dd"
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out reportDate))
            {
                TempData["Message"] = "Lỗi: Định dạng ngày không hợp lệ.";
                return RedirectToAction("Sales");
            }

            var orders = db.Orders
                            .Include(o => o.User)
                            .Where(o => o.Status == "completed" && DbFunctions.TruncateTime(o.OrderDate) == reportDate.Date)
                            .Select(o => new OrderAdminViewModel
                            {
                                OrderId = o.OrderId,
                                OrderDate = o.OrderDate,
                                TotalAmount = o.TotalAmount,
                                Status = o.Status,
                                CustomerName = o.User.FirstName + " " + o.User.LastName,
                                Username = o.User.Username
                            })
                            .ToList();

            ViewBag.ReportDate = reportDate.ToString("dd/MM/yyyy");
            return View(orders);
        }

        // =========================================================
        // [BỔ SUNG] ACTION XUẤT FILE EXCEL BÁO CÁO DOANH THU
        // =========================================================
        public ActionResult ExportExcel()
        {
            // Lấy danh sách các đơn hàng đã hoàn tất
            var data = db.Orders.Where(o => o.Status == "completed")
                                .OrderByDescending(o => o.OrderDate)
                                .ToList();

            // Khởi tạo Excel Package (EPPlus)
            using (var package = new ExcelPackage())
            {
                // Tạo một Worksheet mới
                var worksheet = package.Workbook.Worksheets.Add("Báo cáo Doanh thu");

                // 1. Tạo hàng tiêu đề
                worksheet.Cells[1, 1].Value = "Mã Đơn Hàng";
                worksheet.Cells[1, 2].Value = "Ngày Đặt";
                worksheet.Cells[1, 3].Value = "Khách Hàng";
                worksheet.Cells[1, 4].Value = "Tên Đăng Nhập";
                worksheet.Cells[1, 5].Value = "Tổng Tiền (VNĐ)";

                // Định dạng header (in đậm)
                using (var range = worksheet.Cells[1, 1, 1, 5])
                {
                    range.Style.Font.Bold = true;
                }

                // 2. Đổ dữ liệu từ danh sách vào các ô
                int currentRow = 2;
                foreach (var item in data)
                {
                    worksheet.Cells[currentRow, 1].Value = item.OrderId;
                    worksheet.Cells[currentRow, 2].Value = item.OrderDate.ToString("dd/MM/yyyy HH:mm");
                    worksheet.Cells[currentRow, 3].Value = item.User.FirstName + " " + item.User.LastName;
                    worksheet.Cells[currentRow, 4].Value = item.User.Username;
                    worksheet.Cells[currentRow, 5].Value = item.TotalAmount;

                    // Định dạng số tiền
                    worksheet.Cells[currentRow, 5].Style.Numberformat.Format = "#,##0";
                    currentRow++;
                }

                // Tự động căn chỉnh độ rộng cột
                worksheet.Cells.AutoFitColumns();

                // 3. Xuất file về trình duyệt
                var stream = new MemoryStream();
                package.SaveAs(stream);

                string fileName = "Bao_cao_doanh_thu_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".xlsx";
                string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(stream.ToArray(), contentType, fileName);
            }
        }
    }
}