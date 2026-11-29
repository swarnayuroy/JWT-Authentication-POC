using API_Service.Models.ResponseModel;

namespace API_Service.RepositoryLayer.Interface
{
    public interface IUserRepository
    {
        Task<ResponseDetail> GetAllUsersAsync(string userId, string userType, int page, int pageSize, CancellationToken cancellationToken = default);
        Task<ResponseDetail> GetUserBySearch(string userId, int page, int pageSize, string searchText, CancellationToken cancellationToken = default);
        Task<ResponseDetail> GetUserAsync(string id, CancellationToken cancellationToken = default);
        Task<ResponseDetail> GetUserDetailAsync(string id, CancellationToken cancellationToken = default);
    }
}
