using API_Service.Models.Entities;
using API_Service.Models.DTO;

namespace API_Service.AppData
{
    public interface IService<T> where T : class
    {
        Task<IEnumerable<T>> Get(CancellationToken cancellationToken = default);
        Task<bool> Save(T entity, CancellationToken cancellationToken = default);
        Task<bool> Update(T entity, CancellationToken cancellationToken = default);
        Task<bool> Delete(T entity, CancellationToken cancellationToken = default);
    }
    public interface IUserDetailService
    {
        Task<UserDetail> GetUser(string id, CancellationToken cancellationToken = default);
        Task<UserDetail> GetUserByEmail(string email, CancellationToken cancellationToken = default);
        Task<FullUserDetail> GetUserDetail(string id, CancellationToken cancellationToken = default);
        Task<IEnumerable<UserDetail>> GetUsersByType(string userType, int page = 1, int pageSize = 10, CancellationToken cancellationToken = default);
        Task<IEnumerable<UserDetail>> FindUsers(string searchTerm, int page = 1, int pageSize = 10, CancellationToken cancellationToken = default);
    }
    public interface IAccountService
    {
        Task<Account> GetAccountById(string id, CancellationToken cancellationToken = default);
        Task<Account> GetAccountByUserId(Guid userId, CancellationToken cancellationToken = default);
        Task<Account> CheckAndGetAccount(string userEmail, string password, CancellationToken cancellationToken = default);
    }
}
