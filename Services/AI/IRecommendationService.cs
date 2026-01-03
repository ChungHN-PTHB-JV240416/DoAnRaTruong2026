using System.Collections.Generic;

namespace PhoneStore_New.Services.AI
{
    // Đây là "Cái Cổng": Quy định mọi con AI phải biết làm 2 việc này
    public interface IRecommendationService
    {
        // Việc 1: Học (Train) từ dữ liệu cũ -> Trả về TRUE nếu thành công, FALSE nếu thiếu dữ liệu
        bool TrainModel();

        // Việc 2: Gợi ý (Suggest) sản phẩm cho 1 user
        // Input: Mã User, số lượng muốn gợi ý (limit)
        // Output: Danh sách các ProductId nên mua
        List<int> GetSuggestions(int userId, int limit = 5);
    }
}