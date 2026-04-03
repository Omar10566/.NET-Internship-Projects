using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models; // <-- Required for Swagger UI
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// 1. Add Controllers
builder.Services.AddControllers();

// --- SWAGGER CONFIGURATION START ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Auth API", Version = "v1" });

    // This adds the "Authorize" button to Swagger for testing JWTs
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token in the text input below.\r\n\r\nExample: 'eyJhbGciOiJIUzI1NiIs...'"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement {
        {
            new OpenApiSecurityScheme {
                Reference = new OpenApiReference {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});
// --- SWAGGER CONFIGURATION END ---

// 2. Setup JWT Secret Key
var jwtKey = builder.Configuration["Jwt:Key"] ?? "UR JWT";
var key = Encoding.UTF8.GetBytes(jwtKey);

// 3. Configure Authentication (JWT + OAuth)
builder.Services.AddAuthentication(options =>
{
    // Default to JWT for API calls
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        // Added safety fallbacks in case appsettings.json is missing these
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "MyApp",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "MyAppUsers",
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
})
.AddGoogle(googleOptions =>
{
    googleOptions.ClientId = builder.Configuration["Authentication:Google:ClientId"] ?? "UR CLIENT ID";
    googleOptions.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"] ?? "UR SECRET";
})
.AddMicrosoftAccount(microsoftOptions =>
{
    microsoftOptions.ClientId = builder.Configuration["Authentication:Microsoft:ClientId"] ?? "UR CLIEND ID";
    microsoftOptions.ClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"] ?? "UR SECRET";
});

// 4. Configure Authorization Policies
builder.Services.AddAuthorization(options =>
{
    // Role-based is handled by [Authorize(Roles = "Admin")]

    // Claims-based Policy
    options.AddPolicy("DepartmentOnly", policy =>
        policy.RequireClaim("Department", "IT"));
});

var app = builder.Build();

// --- SWAGGER MIDDLEWARE START ---
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Auth API v1");
    });
}
// --- SWAGGER MIDDLEWARE END ---

// 5. Middleware Pipeline (ORDER MATTERS!)
app.UseHttpsRedirection();

app.UseAuthentication(); // Who are you?
app.UseAuthorization();  // Are you allowed to do this?

app.MapControllers();

app.Run();