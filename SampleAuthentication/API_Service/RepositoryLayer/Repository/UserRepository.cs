using API_Service.AppData;
using API_Service.Models.DTO;
using API_Service.Models.Entities;
using API_Service.Models.ResponseModel;
using API_Service.RepositoryLayer.Interface;
using API_Service.Utils;

namespace API_Service.RepositoryLayer.Repository
{
    public class UserRepository : IUserRepository
    {
        private LoggerService<UserRepository> _logger;
        private readonly IUserDetailService _userDetailService;
        public UserRepository(ILogger<UserRepository> logger, IUserDetailService userDetailService)
        {
            this._logger = new LoggerService<UserRepository>(logger);
            this._userDetailService = userDetailService;
        }
        
        public async Task<ResponseDetail> GetAllUsersAsync(string userId, string userType, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            var users = await _userDetailService.GetUsersByType(userType, page, pageSize, cancellationToken);
            if (users.Any())
            {   
                int totalUserCount = users.Count();
                if (totalUserCount > 0)
                {
                    var paginatedUsers = users.ToList<UserDetail>();
                    _logger.LogDetails(LogType.INFO, $"Fetched page {page} ({paginatedUsers.Count()} of {totalUserCount} users)");

                    if (userType == "Admin")
                    {
                        return new ResponseDataDetail<AdminResult>
                        {
                            Status = true,
                            Message = totalUserCount > 1 ? $"{totalUserCount} users fetched successfully" : "1 user fetched successfully",
                            Data = new AdminResult
                            {
                                Items = new AdminResult().SuffixIdentifiedAdmin(userId, paginatedUsers),
                                ItemCount = totalUserCount,
                                CurrentPage = page,
                                PageSize = pageSize,
                                AdminCount = users.Count(u => u.Role == "Admin"),
                                SuperadminCount = users.Count(u => u.Role == "Superadmin")
                            }
                        };
                    }
                    else
                    {
                        return new ResponseDataDetail<PagedResult<UserDetail>>
                        {
                            Status = true,
                            Message = totalUserCount > 1 ? $"{totalUserCount} users fetched successfully" : "1 user fetched successfully",
                            Data = new PagedResult<UserDetail>
                            {
                                Items = paginatedUsers,
                                ItemCount = totalUserCount,
                                CurrentPage = page,
                                PageSize = pageSize
                            }
                        };
                    }
                }                
            }
            return new ResponseDetail
            {
                Status = false,
                Message = "No users found"
            };
        }        
        
        public async Task<ResponseDetail> GetUserBySearch(string userId, int page, int pageSize, string searchText, CancellationToken cancellationToken = default)
        {
            _logger.LogDetails(LogType.INFO, $"Searching users with term '{searchText}'");
            var users = await _userDetailService.FindUsers(searchText, page, pageSize, cancellationToken);
            if (users.Any())
            {
                int totalUserCount = users.Count();
                if (totalUserCount > 0)
                {
                    var paginatedUsers = users.ToList<UserDetail>();
                    _logger.LogDetails(LogType.INFO, $"Fetched page {page} ({paginatedUsers.Count()} of {totalUserCount} users) for search term '{searchText}'");
                    
                    return new ResponseDataDetail<PagedResult<UserDetail>>
                    {
                        Status = true,
                        Message = totalUserCount > 1 ? $"{totalUserCount} users fetched successfully" : "1 user fetched successfully",
                        Data = new PagedResult<UserDetail>
                        {
                            Items = paginatedUsers,
                            ItemCount = totalUserCount,
                            CurrentPage = page,
                            PageSize = pageSize
                        }
                    };
                }
            }
            return new ResponseDetail
            {
                Status = false,
                Message = $"No users found matching with search text '{searchText}'"
            };
        }
        
        public async Task<ResponseDetail> GetUserAsync(string id, CancellationToken cancellationToken = default)
        {
            var user = await _userDetailService.GetUser(id, cancellationToken);
            if (user != null)
            {
                _logger.LogDetails(LogType.INFO, $"Successfully fetched user: {user.Id}");
                return new ResponseDataDetail<UserDetail>
                {
                    Status = true,
                    Message = "User fetched successfully",
                    Data = user
                };
            }            
            return new ResponseDetail
            {
                Status = false,
                Message = "User not found"
            };
        }
        
        public async Task<ResponseDetail> GetUserDetailAsync(string id, CancellationToken cancellationToken = default)
        {
            var userDetail = await _userDetailService.GetUserDetail(id, cancellationToken);
            if (userDetail != null)
            {
                _logger.LogDetails(LogType.INFO, $"Successfully fetched user detail: {userDetail.Id}");
                return new ResponseDataDetail<FullUserDetail>
                {
                    Status = true,
                    Message = "User detail fetched successfully",
                    Data = userDetail
                };
            }
            return new ResponseDetail
            {
                Status = false,
                Message = "User detail not found"
            };
        }
    }
}
