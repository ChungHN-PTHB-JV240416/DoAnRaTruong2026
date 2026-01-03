using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.ML;
using Microsoft.ML.Trainers;
using PhoneStore_New.Models;

namespace PhoneStore_New.Services.AI
{
    public class MLNetRecommendationService : IRecommendationService
    {
        // Đường dẫn lưu file bộ não AI (Model)
        private static string _modelPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MLModel.zip");
        private readonly PhoneStoreDBEntities db = new PhoneStoreDBEntities();
        private readonly MLContext _mlContext = new MLContext();

        // ==========================================
        // 1. CHỨC NĂNG HỌC (TRAINING)
        // ==========================================
        // [SỬA QUAN TRỌNG]: Đổi void thành bool để khớp với Interface
        public bool TrainModel()
        {
            try
            {
                // BƯỚC A: Lấy dữ liệu lịch sử mua hàng từ SQL
                // Chỉ lấy các đơn hàng đã hoàn tất (Status = "completed" hoặc "4")
                var rawData = from order in db.Orders
                              join item in db.OrderItems on order.OrderId equals item.OrderId
                              where order.UserId != null &&
                                    (order.Status == "completed" || order.Status == "4")
                              select new PurchaseHistory
                              {
                                  UserId = (float)order.UserId,
                                  ProductId = (float)item.ProductId,
                                  Label = 1 // Đánh dấu là "Đã mua"
                              };

                var dataList = rawData.ToList();

                // Nếu dữ liệu quá ít (dưới 5 bản ghi) thì trả về FALSE để báo lỗi
                if (dataList.Count < 5) return false;

                // Chuyển dữ liệu sang định dạng ML.NET
                IDataView trainingDataView = _mlContext.Data.LoadFromEnumerable(dataList);

                // BƯỚC B: Cấu hình thuật toán Matrix Factorization
                var options = new MatrixFactorizationTrainer.Options
                {
                    MatrixColumnIndexColumnName = "UserIdEncoded",
                    MatrixRowIndexColumnName = "ProductIdEncoded",
                    LabelColumnName = "Label",
                    NumberOfIterations = 20, // Số vòng lặp học
                    ApproximationRank = 100  // Độ phức tạp của mô hình
                };

                // Tạo quy trình (Pipeline): Mã hóa ID -> Chạy thuật toán
                var pipeline = _mlContext.Transforms.Conversion.MapValueToKey(outputColumnName: "UserIdEncoded", inputColumnName: "UserId")
                    .Append(_mlContext.Transforms.Conversion.MapValueToKey(outputColumnName: "ProductIdEncoded", inputColumnName: "ProductId"))
                    .Append(_mlContext.Recommendation().Trainers.MatrixFactorization(options));

                // BƯỚC C: Thực hiện Train và Lưu Model ra file .zip
                var model = pipeline.Fit(trainingDataView);
                _mlContext.Model.Save(model, trainingDataView.Schema, _modelPath);

                // Trả về TRUE báo hiệu thành công
                return true;
            }
            catch (Exception)
            {
                // Nếu có lỗi bất ngờ
                return false;
            }
        }

        // ==========================================
        // 2. CHỨC NĂNG GỢI Ý (PREDICTION)
        // ==========================================
        public List<int> GetSuggestions(int userId, int limit = 5)
        {
            // Nếu chưa có file model (chưa train bao giờ) thì trả về rỗng
            if (!File.Exists(_modelPath)) return new List<int>();

            try
            {
                // Load Model đã train lên bộ nhớ
                ITransformer model;
                using (var stream = new FileStream(_modelPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    model = _mlContext.Model.Load(stream, out var schema);
                }

                var predictionEngine = _mlContext.Model.CreatePredictionEngine<PurchaseHistory, ProductPrediction>(model);

                // Lấy danh sách tất cả sản phẩm đang kinh doanh
                var allProductIds = db.Products.Select(p => p.ProductId).ToList();

                // Lấy danh sách sản phẩm user này ĐÃ mua (để loại trừ)
                var boughtProductIds = db.OrderItems
                    .Where(oi => oi.Order.UserId == userId)
                    .Select(oi => oi.ProductId)
                    .ToList();

                var predictions = new List<(int ProductId, float Score)>();

                foreach (var pid in allProductIds)
                {
                    if (boughtProductIds.Contains(pid)) continue; // Bỏ qua sản phẩm đã mua

                    // Dự đoán điểm số (Score)
                    var p = predictionEngine.Predict(new PurchaseHistory
                    {
                        UserId = (float)userId,
                        ProductId = (float)pid
                    });

                    predictions.Add((pid, p.Score));
                }

                // Sắp xếp theo điểm số từ cao xuống thấp -> Lấy top N
                return predictions.OrderByDescending(x => x.Score)
                                  .Take(limit)
                                  .Select(x => x.ProductId)
                                  .ToList();
            }
            catch
            {
                return new List<int>();
            }
        }
    }
}