using System;
using System.ComponentModel.DataAnnotations;

namespace PhoneStore_New.Models.ViewModels
{
    public class OrderHistoryItemViewModel
    {
        public int OrderId { get; set; }

        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy HH:mm}")]
        public DateTime OrderDate { get; set; }

        public decimal TotalAmount { get; set; }

        public string Status { get; set; }

        // [QUAN TRỌNG] Thuộc tính này để hiển thị trạng thái hoàn trả
        public int? ReturnStatus { get; set; }

        // === Thuộc tính tính toán và định dạng ===
        public string FormattedTotalAmount => string.Format("{0:N0} VNĐ", TotalAmount);

        // Logic: Chỉ cho hủy khi trạng thái là pending
        public bool CanCancel => !string.IsNullOrEmpty(Status) && Status.Equals("pending", StringComparison.OrdinalIgnoreCase);
    }
}