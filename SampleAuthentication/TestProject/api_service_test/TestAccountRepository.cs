using API_Service.AppData;
using API_Service.Models.DTO;
using API_Service.Models.Entities;
using API_Service.Models.ResponseModel;
using API_Service.RepositoryLayer.Repository;
using API_Service.Utils;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TestProject.api_service_test
{
    [TestFixture]
    public class TestAccountRepository
    {
        private Mock<ILogger<AccountRepository>> _loggerMock;
        private Mock<IService<User>> _userServiceMock;
        private Mock<IService<Account>> _accountServiceMock;
        private Mock<IUserDetailService> _userDetailServiceMock;
        private Mock<IAccountService> _accountDataServiceMock;
        private Mock<IHandoffManager> _handoffManagerMock;
        private Mock<IJwtManager> _jwtManagerMock = new Mock<IJwtManager>();

        private AccountRepository _repository;
        
        [SetUp]
        public void Setup() {
            _userServiceMock = new Mock<IService<User>>();
            _accountServiceMock = new Mock<IService<Account>>();
            _userDetailServiceMock = new Mock<IUserDetailService>();
            _accountDataServiceMock = new Mock<IAccountService>();
            _loggerMock = new Mock<ILogger<AccountRepository>>();
            _handoffManagerMock = new Mock<IHandoffManager>();
            _repository = new AccountRepository
            (
                _loggerMock.Object, 
                _userServiceMock.Object, 
                _accountServiceMock.Object,
                _userDetailServiceMock.Object,
                _accountDataServiceMock.Object,
                _handoffManagerMock.Object,
                _jwtManagerMock.Object
            );
        }

        #region CheckCredential
        [Test]
        public async Task Check_ReturnsFalse_WhenEmailNotFound()
        {
            //Arrange
            var credential = new UserCredential
            {
                Email = string.Empty,
                Password = "TestJohn@1994"
            };

            //Act
            var result = await _repository.CheckCredential(credential);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Incorrect email"));
        }

        [Test]
        public async Task Check_ReturnsFalse_WhenPasswordIncorrect()
        {
            //Arrange
            var credential = new UserCredential
            {
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994"
            };

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(credential.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail 
            {
                Id = Guid.NewGuid().ToString(),
                Name = "John Doe",
                Email = credential.Email
            });
            
            //Act
            var result = await _repository.CheckCredential(credential);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Incorrect password"));
        }

        [Test]
        public async Task Check_ReturnsFalse_WhenUpdateFails()
        {
            //Arrange
            var userId = Guid.NewGuid();
            var credential = new UserCredential
            {
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994"
            };

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(credential.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail
            {
                Id = userId.ToString(),
                Name = "John Doe",
                Email = credential.Email
            });

            _accountDataServiceMock.Setup(x => x.CheckAndGetAccount(userId.ToString(), credential.Password, It.IsAny<CancellationToken>())).ReturnsAsync(new Account
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Password = credential.Password
            });

            _accountServiceMock.Setup(x => x.Update(It.IsAny<Account>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

            //Act
            var result = await _repository.CheckCredential(credential);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Some error ocurred!"));
        }

        [Test]
        public async Task Check_ReturnsFalse_IfAdminFromAngularClient()
        {
            //Arrange
            var userId = Guid.NewGuid();
            var credential = new UserCredential
            {
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994",
                Client = "angular"
            };
            _userDetailServiceMock.Setup(x => x.GetUserByEmail(credential.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail
            {
                Id = userId.ToString(),
                Name = "John Doe",
                Email = credential.Email,
                Role = "Admin"
            });

            //Act
            var result = await _repository.CheckCredential(credential);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Process revoked."));
        }

        [Test]
        public async Task Check_ReturnsTrue_WhenSuccessful()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var credential = new UserCredential
            {
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994",
                Client = "mvc"
            };

            var expectedToken = "xxxxx.yyyyy.zzzzz";

            var user = new UserDetail
            {
                Id = userId.ToString(),
                Name = "John Doe",
                Email = credential.Email,
                Role = "Superadmin"
            };

            _userDetailServiceMock
                .Setup(x => x.GetUserByEmail(credential.Email, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            _accountDataServiceMock
                .Setup(x => x.CheckAndGetAccount(userId.ToString(), credential.Password, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Account
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Password = credential.Password
                });

            _accountServiceMock
                .Setup(x => x.Update(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            _jwtManagerMock
                .Setup(x => x.GenerateToken(user))
                .Returns(expectedToken);

            // Act
            var result = await _repository.CheckCredential(credential);

            // Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result, Is.TypeOf<ResponseDataDetail<LoginResult>>());

            var dataResult = (ResponseDataDetail<LoginResult>)result;

            Assert.That(dataResult.Data.Type, Is.EqualTo("token"));
            Assert.That(dataResult.Data.Token, Is.EqualTo(expectedToken));
            Assert.That(dataResult.Data.Handoff, Is.Empty);

            _jwtManagerMock.Verify(x => x.GenerateToken(user), Times.Once);
            _accountServiceMock.Verify(x => x.Update(It.Is<Account>(
                account => account.UserId == userId &&
                           account.Id != Guid.Empty &&
                           account.LoggedInAt != null), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task Check_ReturnsTrue_WhenSuccessfulWithHandoff()
        {
            // Arrange
            var userId = Guid.NewGuid();
            var credential = new UserCredential
            {
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994",
                Client = "mvc"
            };

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(credential.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail
            {
                Id = userId.ToString(),
                Name = "John Doe",
                Email = credential.Email,
                Role = "User"
            });

            _accountDataServiceMock.Setup(x => x.CheckAndGetAccount(userId.ToString(), credential.Password, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Account
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Password = credential.Password
                });

            string expectedHandOff = Guid.NewGuid().ToString("N");

            _handoffManagerMock
                .Setup(x => x.Create(userId))
                .ReturnsAsync(expectedHandOff);

            // Act
            var result = await _repository.CheckCredential(credential);

            // Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result, Is.TypeOf<ResponseDataDetail<LoginResult>>());

            var dataResult = (ResponseDataDetail<LoginResult>)result;
            Assert.That(dataResult.Message, Is.EqualTo("hand-off to angular client"));
            Assert.That(dataResult.Data.Type, Is.EqualTo("handoff"));
            Assert.That(dataResult.Data.Token, Is.Empty);
            Assert.That(dataResult.Data.Handoff, Is.Not.Empty);
            Assert.That(dataResult.Data.UserId, Is.EqualTo(userId.ToString()));

            Assert.That(dataResult.Data.Handoff, Is.EqualTo(expectedHandOff));
            _handoffManagerMock.Verify(x => x.Create(userId), Times.Once);
        }
        #endregion

        #region RegisterUser
        [Test]
        public async Task Register_ReturnsFalse_WhenEmailAlreadyExists()
        {
            //Arrange
            var userRegistrationDetail = new UserDetail
            {
                Name = "Max Miller",
                Email = "miller.max@gmail.com",
                Password = "TestMiller@1995"
            };

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(userRegistrationDetail.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail 
            {
                Id = Guid.NewGuid().ToString(),
                Name = userRegistrationDetail.Name,
                Email = userRegistrationDetail.Email,
                Role = "User",
                IsVerified = true
            });

            //Act
            var result = await _repository.RegisterUser(userRegistrationDetail);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("User already exists!"));
        }

        [Test]
        public async Task Register_ReturnsFalse_WhenUserSaveFails()
        {
            //Arrange
            var userRegistrationDetail = new UserDetail
            {
                Name = "John Doe",
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994"
            };
            _userDetailServiceMock.Setup(x => x.GetUserByEmail(userRegistrationDetail.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail());

            _userServiceMock.Setup(x => x.Save(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);      

            //Act
            var result = await _repository.RegisterUser(userRegistrationDetail);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Failed to create user"));
        }

        [Test]
        public async Task Register_RollsBack_WhenAccountSaveFails()
        {
            //Arrange
            var userRegistrationDetail = new UserDetail
            {
                Name = "John Doe",
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994"
            };
            
            User createdUser = new User { Id = Guid.NewGuid() };

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(userRegistrationDetail.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail());
            _userDetailServiceMock.Setup(x => x.GetUser(createdUser.Id.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail { 
                Id = createdUser.Id.ToString() 
            });

            _userServiceMock.Setup(x => x.Save(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .Callback<User, CancellationToken>((user, _) => createdUser = user)
                .ReturnsAsync(true);
            
            Account newAccount = new Account{
                Id = Guid.NewGuid(),
                UserId = createdUser.Id
            };
            _accountServiceMock.Setup(x => x.Save(It.IsAny<Account>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
            _accountDataServiceMock.Setup(x => x.GetAccountById(newAccount.Id.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(newAccount);
            
            _userServiceMock.Setup(x => x.Delete(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);       

            //Act
            var result = await _repository.RegisterUser(userRegistrationDetail);

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("Failed to create account."));

            //Verify that the user deletion was attempted for rollback
            _userServiceMock.Verify(x => x.Delete(createdUser, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task Register_ReturnsTrue_WhenSuccessful()
        {
            //Arrange
            var userRegistrationDetail = new UserDetail
            {
                Name = "John Doe",
                Email = "doe.john@gmail.com",
                Password = "TestJohn@1994"
            };

            User createdUser = new User();

            _userDetailServiceMock.Setup(x => x.GetUserByEmail(userRegistrationDetail.Email, It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail());
            _userServiceMock.Setup(x => x.Save(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            _userServiceMock.Setup(x => x.Save(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .Callback<User, CancellationToken>((user, _) => createdUser = user)
                .ReturnsAsync(true);

            Account createdAccount = new Account();

            _accountServiceMock.Setup(x => x.Save(It.IsAny<Account>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            _accountServiceMock.Setup(x => x.Save(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
                .Callback<Account, CancellationToken>((account, _) => createdAccount = account)
                .ReturnsAsync(true);
            

            //Act
            var result = await _repository.RegisterUser(userRegistrationDetail);

            //Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo("Account created successfully"));
        }
        #endregion

        #region DeleteAccount

        [Test]
        public async Task DeleteAccount_ReturnsTrue_WhenSuccessful()
        {
            //Arrange
            var user = new User { Id = Guid.NewGuid(), Name = "John Doe", Email = "doe.john@gmail.com", Role = "User", IsVerified = true };

            _userDetailServiceMock.Setup(x => x.GetUser(user.Id.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail { 
                Id = user.Id.ToString(),
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                IsVerified = user.IsVerified
            });
            _userServiceMock.Setup(x => x.Delete(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

            //Act
            var result = await _repository.DeleteAccount(user.Id.ToString());

            //Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo($"User, {user.Name} has been deleted successfully."));
        }

        [Test]
        public async Task DeleteAccount_ReturnsFalse_WhenFailed()
        {
            //Arrange
            var user = new User { Id = Guid.NewGuid(), Name = "John Doe", Email = "doe.john@gmail.com", Role = "User", IsVerified = true };

            _userDetailServiceMock.Setup(x => x.GetUser(user.Id.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail
            {
                Id = user.Id.ToString(),
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                IsVerified = user.IsVerified
            });
            _userServiceMock.Setup(x => x.Delete(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

            //Act
            var result = await _repository.DeleteAccount(user.Id.ToString());

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo($"Failed to delete user {user.Name}!"));
        }

        [Test]
        public async Task DeleteAccount_Encounters_Exception()
        {
            // Arrange
            var user = new User { Id = Guid.NewGuid(), Name = "John Doe", Email = "doe.john@gmail.com", Role = "User", IsVerified = true };

            _userDetailServiceMock.Setup(x => x.GetUser(user.Id.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail
            {
                Id = user.Id.ToString(),
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                IsVerified = user.IsVerified
            });

            _userServiceMock
                .Setup(x => x.Delete(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("Database error during user deletion"));

            // Act
            var result = await _repository.DeleteAccount(user.Id.ToString());

            // Assert
            Assert.That(result.Status, Is.False);

            Assert.That(
                result.Message,
                Is.EqualTo($"Some error occurred while deleting user {user.Name}!"));
        }

        #endregion
    }
}
