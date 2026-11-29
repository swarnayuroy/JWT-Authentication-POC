using API_Service.AppData;
using API_Service.Models.DTO;
using API_Service.Models.Entities;
using API_Service.Models.ResponseModel;
using API_Service.RepositoryLayer.Interface;
using API_Service.Utils;

namespace API_Service.RepositoryLayer.Repository
{
    public class AccountRepository : IAccountRepository
    {
        private LoggerService<AccountRepository> _logger;
        private readonly IService<User> _userService;
        private readonly IService<Account> _accountService;
        private readonly IUserDetailService _userDetailService;
        private readonly IAccountService _accountDataService;
        private readonly IHandoffManager _handoffManager;
        private readonly IJwtManager _jwtManager;

        public AccountRepository(
            ILogger<AccountRepository> logger, 
            IService<User> userService, 
            IService<Account> accountService,
            IUserDetailService userDetailService,
            IAccountService accountDataService,
            IHandoffManager handoffManager,
            IJwtManager jwtManager
        )
        {
            this._logger = new LoggerService<AccountRepository>(logger);
            this._userService = userService;
            this._accountService = accountService;
            this._userDetailService = userDetailService;
            this._accountDataService = accountDataService;
            this._handoffManager = handoffManager;
            this._jwtManager = jwtManager;
        }
        
        public async Task<ResponseDetail> CheckCredential(UserCredential userCredential, CancellationToken cancellationToken = default)
        {
            // Find user by email
            _logger.LogDetails(LogType.INFO, $"getting user by email");
            var user = await _userDetailService.GetUserByEmail(userCredential.Email, cancellationToken);
            if (user == null || string.IsNullOrEmpty(user.Id))
            {
                _logger.LogDetails(LogType.WARNING, "incorrect email");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Incorrect email"
                };
            }

            // process revoked for admin user from 'angular' client
            if (userCredential.Client.Equals("angular", StringComparison.OrdinalIgnoreCase) && 
                (user.Role.Equals("admin", StringComparison.OrdinalIgnoreCase) || 
                user.Role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
            {
                _logger.LogDetails(LogType.WARNING, "Revoking the process for admin.");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Process revoked."
                };
            }

            // Find account by verifying the user id and password
            _logger.LogDetails(LogType.INFO, $"Validating password for the user...");
            var account = await _accountDataService.CheckAndGetAccount(user.Id.ToString(), userCredential.Password, cancellationToken);

            if (account == null || account.Id == Guid.Empty)
            {
                _logger.LogDetails(LogType.WARNING, "incorrect password");
                return new ResponseDetail { Status = false, Message = "Incorrect password" };
            }

            // proceed with handoff when client is 'mvc' and role is 'user'
            if (userCredential.Client.Equals("mvc", StringComparison.OrdinalIgnoreCase) &&
                user.Role.Equals("user", StringComparison.OrdinalIgnoreCase))
            {
                var handoff = await _handoffManager.Create(Guid.Parse(user.Id.ToString()));
                _logger.LogDetails(LogType.INFO, "Hand-off process initiated.");
                return new ResponseDataDetail<LoginResult>
                {
                    Status = true,
                    Message = "hand-off to angular client",
                    Data = new LoginResult
                    {
                        Type = "handoff",
                        Handoff = handoff,
                        UserId = user.Id.ToString()
                    }
                };
            }            

            account.LoggedInAt = DateTime.Now;
            if (!await _accountService.Update(account, cancellationToken))
            {
                _logger.LogDetails(LogType.ERROR, $"Failed to save login time for user {user.Id}");
                return new ResponseDetail { Status = false, Message = "Some error ocurred!" };
            }

            _logger.LogDetails(LogType.INFO, $"Generating token for user, {user.Id.ToString()}...");
            string userToken = _jwtManager.GenerateToken(user);
            if (!String.IsNullOrEmpty(userToken))
            {
                _logger.LogDetails(LogType.INFO, "Generated token successfully");
                return new ResponseDataDetail<LoginResult>
                {
                    Status = true,
                    Message = "Account validation successful",
                    Data = new LoginResult
                    {
                        Type = "token",
                        Token = userToken,
                        UserId = user.Id.ToString()
                    }
                };
            }
            _logger.LogDetails(LogType.WARNING, "Failed to generate token!");
            return new ResponseDetail 
            { 
                Status = false,
                Message = "Failed to generate token!"
            };
        }

        public async Task<ResponseDetail> CompleteHandoff(HandoffRequest handoffRequest, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(handoffRequest.Handoff))
            {
                _logger.LogDetails(LogType.WARNING, "Invalid handoff!");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Invalid handoff."
                };
            }
            _logger.LogDetails(LogType.INFO, $"Completing handoff for {handoffRequest.Handoff}...");
            var userId = await _handoffManager.TryConsume(handoffRequest.Handoff);
            if (!userId.HasValue)
            {
                _logger.LogDetails(LogType.WARNING, "Invalid or expired handoff!");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Incorrect or expired handoff."
                };
            }

            _logger.LogDetails(LogType.INFO, $"getting user by {userId.ToString()}, after handoff...");
            var user = await _userDetailService.GetUser(userId.Value.ToString(), cancellationToken);
            
            if (user == null || string.IsNullOrEmpty(user.Id))
            {
                _logger.LogDetails(LogType.WARNING, "Failed to retrieve user information during handoff completion.");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Failed to retrieve user information."
                };
            }

            _logger.LogDetails(LogType.INFO, $"Fetching account for the user...");
            var account = await _accountDataService.GetAccountByUserId(userId.Value, cancellationToken);

            if (account == null || account.Id == Guid.Empty)
            {
                _logger.LogDetails(LogType.WARNING, "Failed to retrieve account information");
                return new ResponseDetail { Status = false, Message = "Failed to retrieve account information" };
            }

            account.LoggedInAt = DateTime.Now;
            if (!await _accountService.Update(account, cancellationToken))
            {
                _logger.LogDetails(LogType.ERROR, $"Failed to save login time for user, {userId.ToString()}");
                return new ResponseDetail { Status = false, Message = "Some error ocurred!" };
            }

            _logger.LogDetails(LogType.INFO, $"Generating token for user, {userId.ToString()}...");
            string userToken = _jwtManager.GenerateToken(user);
            if (string.IsNullOrWhiteSpace(userToken))
            {
                _logger.LogDetails(LogType.WARNING, "Failed to generate token!");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Failed to generate token!"
                };
            }
            _logger.LogDetails(LogType.INFO, $"Generated token successfully for user, {userId.ToString()}");

            return new ResponseDataDetail<LoginResult>
            {
                Status = true,
                Message = "Authentication successful.",
                Data = new LoginResult
                {
                    Token = userToken,
                    UserId = user.Id.ToString()
                }
            };
        }

        public async Task<ResponseDetail> RegisterUser(UserDetail userRegistrationDetail, CancellationToken cancellationToken = default)
        {
            _logger.LogDetails(LogType.INFO, $"Checking if email exists");
            // Get existing users to check for duplicate email
            UserDetail existingUsers = await _userDetailService.GetUserByEmail(userRegistrationDetail.Email, cancellationToken);            
            if (!string.IsNullOrEmpty(existingUsers.Email))
            {
                _logger.LogDetails(LogType.WARNING, $"The email is in use");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "User already exists!"
                };
            }

            // Create new user DTO
            var newUser = new User
            {
                Id = Guid.NewGuid(),
                Name = userRegistrationDetail.Name,
                Email = userRegistrationDetail.Email,
                Role = "User",
                IsVerified = false
            };
            // Save user
            bool userSaved = await _userService.Save(newUser, cancellationToken);

            if (!userSaved)
            {
                _logger.LogDetails(LogType.WARNING, $"Saving user process has been failed!");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Failed to create user"
                };
            }
            _logger.LogDetails(LogType.INFO, $"New user, {newUser.Name} saved with id {newUser.Id}");

            // Create account for the user
            var newAccount = new Account
            {
                Id = Guid.NewGuid(),
                UserId = newUser.Id,
                Password = userRegistrationDetail.Password,
                CreatedAt = DateTime.Now
            };

            // Save account
            bool accountSaved = await _accountService.Save(newAccount, cancellationToken);

            // Rollback: If account save fails, delete the user that was just saved
            if (!accountSaved)
            {
                _logger.LogDetails(LogType.WARNING, $"Account saving process failed");
                await RollBackProcess(newUser, newAccount, RollbackOperation.REMOVE);

                return new ResponseDetail
                {
                    Status = false,
                    Message = "Failed to create account."
                };
            }
            
            _logger.LogDetails(LogType.INFO, $"Account information saved for respective user, {newUser.Name}");
            return new ResponseDetail
            {
                Status = true,
                Message = "Account created successfully"
            };
        }

        public async Task<ResponseDetail> DeleteAccount(string userId, CancellationToken cancellationToken = default) {
            #region Find user and account details

            // Find user by Id
            _logger.LogDetails(LogType.INFO, $"getting user by id");
            var user = await _userDetailService.GetUser(userId, cancellationToken);
            if (user == null)
            {
                _logger.LogDetails(LogType.WARNING, "Couldn't find user with the provided ID");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "User not found"
                };
            }

            //// Get all accounts
            //var accounts = await _accountService.Get();

            ////Find account by userId
            //_logger.LogDetails(LogType.INFO, $"getting account by userId");
            //var account = accounts.FirstOrDefault(account=> account.UserId.ToString() == userId);
            //if (account == null) 
            //{ 
            //    _logger.LogDetails(LogType.WARNING, "Couldn't find account for the user ID");
            //    return new ResponseDetail
            //    {
            //        Status = false,
            //        Message = "Account details not found!"
            //    };
            //}

            #endregion

            #region Proceed to delete user and account

            ResponseDetail response = new ResponseDetail();
            try
            {
                // Wait for both tasks to complete and collect results
                var isUserDeleted = await _userService.Delete(new User
                {
                    Id = Guid.Parse(userId),
                    Name = user.Name,
                    Email = user.Email,
                    Role = user.Role,
                    IsVerified = user.IsVerified
                }, cancellationToken);

                if (isUserDeleted) {
                    _logger.LogDetails(LogType.INFO, $"User, {user.Name} has been deleted successfully.");
                    response = new ResponseDetail
                    {
                        Status = true,
                        Message = $"User, {user.Name} has been deleted successfully."
                    };                    
                }
                else
                {
                    _logger.LogDetails(LogType.INFO, $"Failed to delete user {user.Name}");
                    response = new ResponseDetail
                    {
                        Status = false,
                        Message = $"Failed to delete user {user.Name}!"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogDetails(LogType.ERROR, $"{ex.Message}");
                //await RollBackProcess(user, account, RollbackOperation.RETAIN);
                response = new ResponseDetail
                {
                    Status = false,
                    Message = $"Some error occurred while deleting user {user.Name}!"
                };
            }

            return response;

            #endregion
        }

        public async Task<ResponseDetail> EmailExists(string email)
        {
            _logger.LogDetails(LogType.INFO, $"getting user by email");
            var user = await _userDetailService.GetUserByEmail(email);
            if (user == null)
            {
                _logger.LogDetails(LogType.WARNING, "incorrect email");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "This email does not exist!"
                };
            }

            _logger.LogDetails(LogType.INFO, $"Email exists, generating OTP...");
            string newOtp = await Task.Run(() => ProcessOtpService.GenerateOtp(Guid.Parse(user.Id), user.Email));

            if (!string.IsNullOrEmpty(newOtp))
            {
                _logger.LogDetails(LogType.INFO, $"OTP: {newOtp} generated successfully");
                return new ResponseDetail
                {
                    Status = true,
                    Message = "OTP has been sent to your email address"
                };
            }
            _logger.LogDetails(LogType.WARNING, $"Failed to generate OTP for email {user.Email}");
            return new ResponseDetail
            {
                Status = false,
                Message = "Some error occurred!"
            };
        }

        public async Task<ResponseDetail> Verify(VerifyAccount detail)
        {
            bool isVerified = await Task.Run(() => ProcessOtpService.ValidateOtp(detail.Email, detail.Otp));

            // logged in user needs to update their account verification status once verified
            if (isVerified && detail.IsLoggedIn)
            {
                _logger.LogDetails(LogType.INFO, $"OTP verification for email {detail.Email} is successful");

                // Find user by email
                _logger.LogDetails(LogType.INFO, $"getting user by email");
                var user = await _userDetailService.GetUserByEmail(detail.Email);
                if (user != null)
                {
                    bool isUpdated = await _userService.Update(new User
                    {
                        Id = Guid.Parse(user.Id),
                        Name = user.Name,
                        Email = user.Email,
                        Role = user.Role,
                        IsVerified = true
                    });
                    await Task.Run(() => ProcessOtpService.ClearOtp(detail.Email));

                    if (isUpdated) 
                    {
                        _logger.LogDetails(LogType.INFO, $"Email: {detail.Email} has been verified successfully");                       

                        return new ResponseDetail
                        {
                            Status = true,
                            Message = "Account verified successfully"
                        };
                    }                    
                }
                
                _logger.LogDetails(LogType.WARNING, $"Failed to verify account for email: {detail.Email}");
                return new ResponseDetail
                {
                    Status = false,
                    Message = "Oops! some error ocurred."
                };
            }

            if (isVerified)
            {
                await Task.Run(() => ProcessOtpService.ClearOtp(detail.Email));
            }           
            
            _logger.LogDetails(LogType.INFO, $"OTP verification for email {detail.Email} is {(isVerified ? "successful" : "not successful")}");
            return new ResponseDetail
            {
                Status = isVerified,
                Message = isVerified ? "Account verified successfully" : "Invalid OTP"
            };
        }

        public async Task<ResponseDetail> SetPassword(UserCredential userCredential)
        {
            // Find user by email
            _logger.LogDetails(LogType.INFO, $"Getting user by email...");
            var user = await _userDetailService.GetUserByEmail(userCredential.Email);

            if (user != null)
            {
                bool isSuccess = await Task.Run(() => ProcessOtpService.GetSuccessStatus(Guid.Parse(user.Id), user.Email));

                if (isSuccess)
                {
                    // Find account by userId and verify password
                    _logger.LogDetails(LogType.INFO, $"Fetching account detail by user id and password...");
                    var account = await _accountDataService.CheckAndGetAccount(user.Id.ToString(), userCredential.Password);

                    if (account != null)
                    {
                        _logger.LogDetails(LogType.INFO, $"Successfully fetched account, setting new password for the account...");
                        account.Password = userCredential.Password;
                        bool isPasswordSet = await _accountService.Update(account);

                        if (isPasswordSet)
                        {
                            _logger.LogDetails(LogType.INFO, $"Password has been set successfully.");
                            await Task.Run(() => ProcessOtpService.ClearOtp(user.Email));

                            return new ResponseDetail
                            {
                                Status = true,
                                Message = "Password has been set successfully"
                            };
                        }
                    }
                    await Task.Run(() => ProcessOtpService.ClearOtp(user.Email));
                }

                _logger.LogDetails(LogType.WARNING, $"Denied to set password for email: {userCredential.Email}");
            }

            return new ResponseDetail
            {
                Status = false,
                Message = "Error occurred while setting password!"
            };
        }

        public async Task RollBackProcess(User userDetail, Account accountDetail, RollbackOperation operation)
        {
            var (isUserExists, isAccountExists) = await Task.WhenAll(
                _userDetailService.GetUser(userDetail.Id.ToString()).ContinueWith(task => task.Result != null),
                _accountDataService.GetAccountById(accountDetail.Id.ToString()).ContinueWith(task => task.Result != null)
            ).ContinueWith(task =>
            {
                var results = task.Result;
                return ((bool)results[0], (bool)results[1]);
            });
            switch (operation)
            {
                case RollbackOperation.RETAIN:
                    if (!isUserExists)
                    {
                        await _userService.Save(userDetail);
                    }
                    if (!isAccountExists)
                    {
                        await _accountService.Save(accountDetail);
                    }
                    _logger.LogDetails(LogType.INFO, $"Rollback: User with id {userDetail.Id} has been retained.");
                    break;
                case RollbackOperation.REMOVE:
                    if (isUserExists)
                    {
                        await _userService.Delete(userDetail);
                    }
                    if (isAccountExists)
                    {
                        await _accountService.Delete(accountDetail);
                    }
                    _logger.LogDetails(LogType.INFO, $"Rollback: User with id {userDetail.Id} has been removed.");
                    break;
                default:
                    _logger.LogDetails(LogType.WARNING, $"Rollback: Unknown operation '{operation}' specified."); 
                    break;
            }
        }
    }
}
