using Microsoft.ML.Data;

namespace PhoneStore_New.Services.AI
{
    // 1. INPUT: Dữ liệu lịch sử mua hàng (để dạy cho AI)
    public class PurchaseHistory
    {
        // UserId: Mã khách hàng
        [LoadColumn(0)]
        public float UserId { get; set; }

        // ProductId: Mã sản phẩm
        [LoadColumn(1)]
        public float ProductId { get; set; }

        // Label: Nhãn (1 = Đã mua/Thích)
        [LoadColumn(2)]
        public float Label { get; set; }
    }

    // 2. OUTPUT: Kết quả dự đoán của AI
    public class ProductPrediction
    {
        // Label: Giá trị thực tế (ít dùng khi predict)
        public float Label { get; set; }

        // Score: Điểm số dự đoán (Càng cao = Khách càng thích sản phẩm này)
        public float Score { get; set; }
    }
}