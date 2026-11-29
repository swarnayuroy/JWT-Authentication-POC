using API_Service.AppData;
using API_Service.AppData.DataService;
using API_Service.Models.DTO;
using API_Service.Models.Entities;
using API_Service.RepositoryLayer.Interface;
using API_Service.RepositoryLayer.Repository;
using API_Service.Utils;
using API_Service.Utils.Middleware;
using DataContext.DataProvider;
using DataContext.DataService;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Reflection;
using System.Security.Claims;
using System.Text;

// Configure log4net to use project directory instead of bin directory
var projectDirectory = Directory.GetParent(AppContext.BaseDirectory)!.Parent!.Parent!.FullName;
var logRepository = log4net.LogManager.GetRepository(Assembly.GetEntryAssembly());
var log4netConfigFile = new FileInfo(Path.Combine(projectDirectory, "log4net.config"));
log4net.Config.XmlConfigurator.Configure(logRepository, log4netConfigFile);

// Set the log file path to project directory
log4net.GlobalContext.Properties["ProjectDirectory"] = projectDirectory;

var builder = WebApplication.CreateBuilder(args);
var redisConnectionTest = await RedisConnectionTest.CreateAsync(builder.Configuration);

// Add services to the container.
builder.Logging.ClearProviders();
builder.Logging.AddLog4Net();
builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var jwtSecurityScheme = new OpenApiSecurityScheme
    {
        BearerFormat = "JWT",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = JwtBearerDefaults.AuthenticationScheme,
        Description = "Enter your JWT Token",
        Reference = new OpenApiReference
        {
            Id = JwtBearerDefaults.AuthenticationScheme,
            Type = ReferenceType.SecurityScheme
        }
    };

    options.AddSecurityDefinition("Bearer", jwtSecurityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {jwtSecurityScheme, Array.Empty<string>()}
    });
});

// Register DbContext with connection string from appsettings.json
var connectionName = string.Empty;
if (builder.Environment.IsDevelopment())
{
    connectionName = "DefaultConnection";
    Console.WriteLine($"Running in development environment.");
}
else
{
    connectionName = "AzureDBConnection";
    Console.WriteLine($"Running in non-development environment.");
}
var connectionString = builder.Configuration.GetConnectionString(connectionName)
    ?? throw new InvalidOperationException($"{connectionName} is not configured.");
builder.Services.AddDbContext<AuthenticationDbContext>(options 
    => options.UseSqlServer(connectionString));

// Add CORS policy to allow MVC web app to call this API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClientApps", policy =>
    {
        policy.WithOrigins(
            "https://localhost:44328", // web client
            "http://localhost:4200"    // angular-web client
            )
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Content-Type", "Authorization")
            .AllowCredentials();
    });
});

//builder.Services.AddScoped<IDataProvider, AccountData>();
//builder.Services.AddScoped<IDataService, AccountData>();

builder.Services.AddScoped<IContextProvider, DataAccessLayer>();
builder.Services.AddScoped<IContextService, DataAccessLayer>();
builder.Services.AddScoped<IUnitOfWork, ExecuteContextTask>();

builder.Services.AddScoped<IService<User>, SampleDataService<User>>();
builder.Services.AddScoped<IService<Account>, SampleDataService<Account>>();
builder.Services.AddScoped<IUserDetailService, UserDataService>();
builder.Services.AddScoped<IAccountService, AccountDataService>();

builder.Services.AddScoped<IJwtManager, JwtManager>();
builder.Services.AddSingleton<IHandoffManager, HandoffManager>();
builder.Services.AddSingleton<RedisConnectionTest>(redisConnectionTest);
builder.Services.AddScoped<SqlConnectionService>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = true;
    options.SaveToken = true;
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.Request.Cookies.TryGetValue("auth_token", out var token) && !string.IsNullOrWhiteSpace(token))
            {
                context.Token = token;
            }

            return Task.CompletedTask;
        }
    };
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = builder.Configuration["JwtConfig:Issuer"],
        ValidAudience = builder.Configuration["JwtConfig:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["JwtConfig:Key"]!)),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        RoleClaimType = ClaimTypes.Role
    };
});

builder.Services.AddAuthorization();
var app = builder.Build();

//Test SQL connection on startup
using (var scope = app.Services.CreateScope())
{
    var sqlConnectionService = scope.ServiceProvider.GetRequiredService<SqlConnectionService>();
    await sqlConnectionService.TestConnectionAsync();
}

// Configure the HTTP request pipeline.
app.UseApiMiddleware();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

// Enable CORS
app.UseCors("AllowClientApps");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

try
{
    await app.RunAsync();
}
finally
{
    await redisConnectionTest.DisposeAsync();
}
