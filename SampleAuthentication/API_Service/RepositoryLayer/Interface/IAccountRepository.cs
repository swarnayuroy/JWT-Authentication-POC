using API_Service.Models.DTO;
using API_Service.Models.ResponseModel;

namespace API_Service.RepositoryLayer.Interface
{
    public interface IAccountRepository
    {
        Task<ResponseDetail> CheckCredential(UserCredential userCredential, CancellationToken cancellationToken = default);
        Task<ResponseDetail> CompleteHandoff(HandoffRequest handoffRequest, CancellationToken cancellationToken = default);
        Task<ResponseDetail> RegisterUser(UserDetail userRegistrationDetail, CancellationToken cancellationToken = default);
        Task<ResponseDetail> DeleteAccount(string userId, CancellationToken cancellationToken = default);
        Task<ResponseDetail> EmailExists(string email);
        Task<ResponseDetail> Verify(VerifyAccount detail);
        Task<ResponseDetail> SetPassword(UserCredential userCredential);
    }
}
