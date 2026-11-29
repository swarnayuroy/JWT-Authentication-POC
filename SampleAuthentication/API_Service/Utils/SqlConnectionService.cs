using Microsoft.Data.SqlClient;

namespace API_Service.Utils
{
    public class SqlConnectionService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;

        public SqlConnectionService(IConfiguration configuration, IWebHostEnvironment environment)
        {
            _configuration = configuration;
            _environment = environment;
        }

        public async Task<bool> TestConnectionAsync() 
        {
            var connectionName = _environment.IsDevelopment() ? "DefaultConnection" : "AzureDBConnection";
            var connectionString = _configuration.GetConnectionString(connectionName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"{connectionName} is not configured.");
            }
            try
            {
                using (var connection = new SqlConnection(connectionString))
                {
                    await connection.OpenAsync();
                    await using var command = new SqlCommand("SELECT 1", connection);
                    await command.ExecuteScalarAsync();

                    Console.WriteLine($"Connected to {connectionName} successfully.");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to connect using {connectionName}.");
                Console.WriteLine($"Error: {ex.Message}");
                return false;
            }
        }
    }
}
