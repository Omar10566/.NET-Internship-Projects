using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;

    public AuthController(IConfiguration config)
    {
        _config = config;
    }

    // --- SECTION 1: MANUAL JWT LOGIN ---
    // Use this for testing Role-based and Claims-based auth in Swagger
    [HttpPost("login")]
    public IActionResult Login(string username)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, username),
            new Claim(ClaimTypes.Role, "Admin"),
            new Claim("Department", "IT") // Added for your "DepartmentOnly" policy
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_config["Jwt:Key"] ?? "_3V_0AP1DGqnPfplGZq0Z0nhHaTb_jKRjUcu4MaGRAU")
        );

        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "MyApp",
            audience: _config["Jwt:Audience"] ?? "MyAppUsers",
            claims: claims,
            expires: DateTime.Now.AddHours(1),
            signingCredentials: creds
        );

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token)
        });
    }

    // --- SECTION 2: GOOGLE OAUTH ---
    [HttpGet("google-login")]
    public IActionResult GoogleLogin()
    {
        // Triggers the challenge and tells Google where to send the user AFTER the internal /signin-google
        var properties = new AuthenticationProperties { RedirectUri = Url.Action("ExternalResponse") };
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    // --- SECTION 3: MICROSOFT OAUTH ---
    [HttpGet("microsoft-login")]
    public IActionResult MicrosoftLogin()
    {
        var properties = new AuthenticationProperties { RedirectUri = Url.Action("ExternalResponse") };
        return Challenge(properties, MicrosoftAccountDefaults.AuthenticationScheme);
    }

    // --- SECTION 4: CALLBACK HANDLER ---
    [HttpGet("external-response")]
    public async Task<IActionResult> ExternalResponse()
    {
        // This helper retrieves the user information that was parsed by the middleware
        var result = await HttpContext.AuthenticateAsync(User.Identity?.AuthenticationType);

        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return BadRequest("External authentication failed.");
        }

        var claims = User.Claims.Select(c => new
        {
            c.Type,
            c.Value
        });

        return Ok(new
        {
            Message = "External login successful!",
            User = User.Identity?.Name,
            Claims = claims
        });
    }
}