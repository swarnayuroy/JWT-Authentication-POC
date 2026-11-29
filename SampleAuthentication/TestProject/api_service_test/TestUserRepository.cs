using API_Service.AppData;
using API_Service.Models.DTO;
using API_Service.Models.Entities;
using API_Service.Models.ResponseModel;
using API_Service.RepositoryLayer.Repository;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace TestProject.api_service_test
{
    [TestFixture]
    public class TestUserRepository
    {
        private Mock<ILogger<UserRepository>> _loggerMock;
        private Mock<IUserDetailService> _userDetailServiceMock;

        private UserRepository _repository;

        [SetUp]
        public void Setup()
        {
            _loggerMock = new Mock<ILogger<UserRepository>>();
            _userDetailServiceMock = new Mock<IUserDetailService>();            

            _repository = new UserRepository(
                _loggerMock.Object,
                _userDetailServiceMock.Object
            );
        }

        #region GetAllUsersAsync
        [Test]
        public async Task GetAllUsersAsync_ReturnsFalse_WhenNoUsersFound()
        {
            // Arrange
            _userDetailServiceMock.Setup(x => x.GetUsersByType("Admin", 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail>());

            // Act
            var result = await _repository.GetAllUsersAsync(userId: Guid.NewGuid().ToString(), userType: "User", page: 1, pageSize: 5);

            // Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("No users found"));
        }

        [Test]
        public async Task GetAllUsersAsync_ReturnsSingleUser_WhenOneUserExists()
        {
            // Arrange
            _userDetailServiceMock.Setup(x => x.GetUsersByType("User", 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail>
            {
                new UserDetail
                {
                    Id = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e",
                    Name = "Max Miller",
                    Email = "miller.max@gmail.com",
                    Role = "User",
                    IsVerified = true
                }
            });

            // Act
            var result = await _repository.GetAllUsersAsync(userId: Guid.NewGuid().ToString(), userType: "User", page: 1, pageSize: 5);
            var dataResult = result as ResponseDataDetail<PagedResult<UserDetail>>;
            var userDetail = dataResult!.Data.Items.First();

            // Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo("1 user fetched successfully"));
            Assert.That(result, Is.TypeOf<ResponseDataDetail<PagedResult<UserDetail>>>());
            Assert.That(dataResult.Data.ItemCount, Is.EqualTo(1));
            Assert.That(dataResult.Data.CurrentPage, Is.EqualTo(1));

            Assert.That(userDetail.Password, Is.EqualTo(string.Empty)); // Ensure password hidden
            Assert.That(userDetail.Email, Is.EqualTo("miller.max@gmail.com"));
        }

        [Test]
        public async Task GetAllUsersAsync_ReturnsMultipleUsers_WhenMoreThanOneExists()
        {
            // Arrange
            _userDetailServiceMock.Setup(x => x.GetUsersByType("Admin", 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail>
            {
                new UserDetail
                {
                    Id = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e",
                    Name = "John Doe",
                    Email = "doe.john@gmail.com",
                    Role = "Superadmin",
                    IsVerified = false
                },
                new UserDetail
                {
                    Id = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e",
                    Name = "Jane Doe",
                    Email = "doe.jane@gmail.com",
                    Role = "Admin",
                    IsVerified = true
                }
            });

            // Act
            var result = await _repository.GetAllUsersAsync(userId: "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e", userType: "Admin", page: 1, pageSize: 5);
            var dataResult = result as ResponseDataDetail<AdminResult>;

            // Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo("2 users fetched successfully"));
            Assert.That(dataResult!.Data.ItemCount, Is.EqualTo(2));
            Assert.That(dataResult!.Data.AdminCount, Is.EqualTo(1));
            Assert.That(dataResult!.Data.SuperadminCount, Is.EqualTo(1));
        }
        #endregion

        #region GetUserBySearch
        [Test]
        public async Task GetUserBySearch_WhenSearchTextMatchesName()
        {
            // Arrange
            string searchTerm = "Doe";
            _userDetailServiceMock.Setup(x => x.FindUsers(searchTerm, 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail>
            {
                new UserDetail
                {
                    Id = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e",
                    Name = "John Doe",
                    Email = "doe.john@gmail.com",
                    Role = "User",
                    IsVerified = true
                },
                new UserDetail
                {
                    Id = "4b79aeeb-96cd-49bf-abf0-8b5f6f693467",
                    Name = "Jane Doe",
                    Email = "doe.jane@gmail.com",
                    Role = "User",
                    IsVerified = true
                }
            });

            //Act
            var result = await _repository.GetUserBySearch(userId: Guid.NewGuid().ToString(), page: 1, pageSize: 5, searchText: searchTerm);
            var dataResult = result as ResponseDataDetail<PagedResult<UserDetail>>;

            //Assert
            Assert.That(result.Status, Is.True);
            Assert.That(dataResult!.Data.ItemCount, Is.EqualTo(2));
            Assert.That(dataResult!.Data.Items.All(User => User.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)), Is.True);
        }

        [Test]
        public async Task GetUserBySearch_WhenSearchTextMatchesEmail()
        {
            // Arrange
            string searchTerm = "@gmail.com";
            _userDetailServiceMock.Setup(x => x.FindUsers(searchTerm, 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail>
            {
                new UserDetail
                {
                    Id = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e",
                    Name = "John Doe",
                    Email = "doe.john@gmail.com",
                    Role = "User",
                    IsVerified = true
                },
                new UserDetail
                {
                    Id = "4b79aeeb-96cd-49bf-abf0-8b5f6f693467",
                    Name = "Jane Doe",
                    Email = "doe.jane@gmail.com",
                    Role = "User",
                    IsVerified = true
                }
            });

            //Act
            var result = await _repository.GetUserBySearch(userId: Guid.NewGuid().ToString(), page: 1, pageSize: 5, searchText: searchTerm);
            var dataResult = result as ResponseDataDetail<PagedResult<UserDetail>>;

            //Assert
            Assert.That(result.Status, Is.True);
            Assert.That(dataResult!.Data.ItemCount, Is.EqualTo(2));
            Assert.That(dataResult!.Data.Items.All(User => User.Email.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)), Is.True);
        }

        [Test]
        public async Task GetUserBySearch_WhenSearchTextHasNoMatch()
        {
            // Arrange
            string searchTerm = "XYZ";
            _userDetailServiceMock.Setup(x => x.FindUsers(searchTerm, 1, 5, It.IsAny<CancellationToken>())).ReturnsAsync(new List<UserDetail> {});

            //Act
            var result = await _repository.GetUserBySearch(userId: Guid.NewGuid().ToString(), page: 1, pageSize: 5, searchText: searchTerm);
            var dataResult = result as ResponseDataDetail<PagedResult<UserDetail>>;

            //Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo($"No users found matching with search text '{searchTerm}'"));
        }
        #endregion

        #region GetUserAsync
        [Test]
        public async Task GetUserAsync_ReturnsFalse_WhenUserNotFound()
        {
            // Arrange
            _userDetailServiceMock.Setup(x => x.GetUser("4d96c0ff-6f5e-4433-b7ed-46fa38974d79", It.IsAny<CancellationToken>())).ReturnsAsync(new UserDetail());

            // Act
            var result = await _repository.GetUserAsync(Guid.NewGuid().ToString());

            // Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("User not found"));
        }

        [Test]
        public async Task GetUserAsync_ReturnsUser_WhenUserExists()
        {
            //Arrange
            string userId = "1e61f4a4-0e98-4fd9-bfc4-0c1c0da4a66e";
            var user = new UserDetail
            {
                Id = userId,
                Name = "John Doe",
                Email = "doe.john@gmail.com",
                Role = "SuperAdmin",
                IsVerified = true,
            };
            _userDetailServiceMock.Setup(x => x.GetUser(userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);

            //Act
            var result = await _repository.GetUserAsync(userId);
            var dataResult = result as ResponseDataDetail<UserDetail>;


            //Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo("User fetched successfully"));
            Assert.That(result, Is.TypeOf<ResponseDataDetail<UserDetail>>());

            
            Assert.That(dataResult!.Data.Password, Is.EqualTo(string.Empty)); // Password hidden
            Assert.That(dataResult.Data.Name, Is.EqualTo("John Doe"));
        }
        #endregion

        #region GetUserDetailAsync
        [Test]
        public async Task GetUserDetailAsync_ReturnsFalse_WhenUserNotFound()
        {
            // Arrange
            _userDetailServiceMock.Setup(x => x.GetUserDetail("4d96c0ff-6f5e-4433-b7ed-46fa38974d79", It.IsAny<CancellationToken>())).ReturnsAsync(new FullUserDetail());

            // Act
            var result = await _repository.GetUserDetailAsync(Guid.NewGuid().ToString());

            // Assert
            Assert.That(result.Status, Is.False);
            Assert.That(result.Message, Is.EqualTo("User detail not found"));
        }

        [Test]
        public async Task GetUserDetailAsync_ReturnsUser_WhenUserExists()
        {
            // Arrange
            string userId = "4d96c0ff-6f5e-4433-b7ed-46fa38974d79";
            var fullUserDetail = new FullUserDetail
            {
                Id = userId,
                Name = "John Doe",
                Email = "doe.john@gmail.com",
                IsVerified = true,
                LoggedInAt = DateTime.Now,
                AccountOld = Convert.ToString(DateTime.Parse("2026-03-01T10:15:30"))
            };
            _userDetailServiceMock.Setup(x => x.GetUserDetail(userId, It.IsAny<CancellationToken>())).ReturnsAsync(fullUserDetail);

            // Act
            var result = await _repository.GetUserDetailAsync(userId);
            var dataResult = result as ResponseDataDetail<FullUserDetail>;

            // Assert
            Assert.That(result.Status, Is.True);
            Assert.That(result.Message, Is.EqualTo("User detail fetched successfully"));
            Assert.That(result, Is.TypeOf<ResponseDataDetail<FullUserDetail>>());
            Assert.That(dataResult!.Data.Name, Is.EqualTo("John Doe"));
        }
        #endregion
    }
}
