// Day 3 reference solution: the Day 2 student CRUD API, secured with
// bcrypt password hashing, JWT access tokens, refresh tokens and roles.

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---- JWT settings (appsettings.json, section "Jwt") ----
var jwt = builder.Configuration.GetSection("Jwt");
var issuer = jwt["Issuer"]!;
var audience = jwt["Audience"]!;
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
var accessTokenLifetime = TimeSpan.FromMinutes(jwt.GetValue("AccessTokenMinutes", 15));
var refreshTokenLifetime = TimeSpan.FromDays(jwt.GetValue("RefreshTokenDays", 7));

// ---- Authentication: who are you? (401 when missing or invalid) ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // keep short claim names: sub, name, role
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,      // expire exactly on time
            NameClaimType = "name",
            RoleClaimType = "role",
        };
    });

// ---- Authorization: what may you do? (403 when not allowed) ----
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole("admin"));

// ---- Swagger, with an Authorize button for the Bearer token ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken from /api/v1/auth/login",
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
        }] = Array.Empty<string>(),
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "Hello, World!");

// ---- In-memory stores (reset on restart) ----
var users = new List<User>();
var refreshTokens = new Dictionary<string, RefreshToken>();
var students = new List<Student> { new(1, "Ali", "ali@example.com") };
var nextStudentId = 2;

// =====================================================================
// Auth endpoints
// =====================================================================
var auth = app.MapGroup("/api/v1/auth");

// Register: hash the password with bcrypt, never store it in clear text.
// The first account becomes admin so the class can test roles.
auth.MapPost("/register", (Credentials input) =>
{
    if (string.IsNullOrWhiteSpace(input.Username) || (input.Password?.Length ?? 0) < 8)
        return Results.BadRequest("Username is required and the password needs 8+ characters.");

    if (users.Any(u => u.Username.Equals(input.Username, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict("That username is taken.");

    var role = users.Count == 0 ? "admin" : "user";
    var hash = BCrypt.Net.BCrypt.HashPassword(input.Password, workFactor: 12);
    var user = new User(users.Count + 1, input.Username, hash, role);
    users.Add(user);

    return Results.Created($"/api/v1/auth/users/{user.Id}", new { user.Id, user.Username, user.Role });
});

// Login: check the password, then issue an access token and a refresh token.
auth.MapPost("/login", (Credentials input) =>
{
    var user = users.Find(u => u.Username.Equals(input.Username, StringComparison.OrdinalIgnoreCase));
    if (user is null || !BCrypt.Net.BCrypt.Verify(input.Password, user.PasswordHash))
        return Results.Unauthorized(); // same answer for both: don't reveal which part was wrong

    return Results.Ok(IssueTokens(user));
});

// Refresh: trade a valid refresh token for a new pair (the old one is used up).
auth.MapPost("/refresh", (RefreshRequest input) =>
{
    if (!refreshTokens.Remove(input.RefreshToken, out var stored) || stored.Expires < DateTime.UtcNow)
        return Results.Unauthorized();

    var user = users.Find(u => u.Id == stored.UserId);
    return user is null ? Results.Unauthorized() : Results.Ok(IssueTokens(user));
});

// Logout: revoke the refresh token. The access token stays valid until it expires.
auth.MapPost("/logout", (RefreshRequest input) =>
{
    refreshTokens.Remove(input.RefreshToken);
    return Results.NoContent();
}).RequireAuthorization();

// Who am I? Reads the claims from the verified token.
auth.MapGet("/me", (ClaimsPrincipal user) => new
{
    Id = user.FindFirstValue("sub"),
    Username = user.Identity!.Name,
    Role = user.FindFirstValue("role"),
}).RequireAuthorization();

// =====================================================================
// Student endpoints: any signed-in user can read and write,
// only an admin can delete.
// =====================================================================
var api = app.MapGroup("/api/v1/students").RequireAuthorization();

api.MapGet("/", (string? name) =>
    name is null
        ? students
        : students.Where(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList());

api.MapGet("/{id:int}", (int id) =>
{
    var student = students.Find(x => x.Id == id);
    return student is null ? Results.NotFound() : Results.Ok(student);
});

api.MapPost("/", (StudentInput input) =>
{
    var error = Validate(input);
    if (error is not null)
        return Results.BadRequest(error);

    var student = new Student(nextStudentId++, input.Name, input.Email);
    students.Add(student);
    return Results.Created($"/api/v1/students/{student.Id}", student);
});

api.MapPut("/{id:int}", (int id, StudentInput input) =>
{
    var index = students.FindIndex(x => x.Id == id);
    if (index < 0)
        return Results.NotFound();

    var error = Validate(input);
    if (error is not null)
        return Results.BadRequest(error);

    students[index] = new Student(id, input.Name, input.Email);
    return Results.Ok(students[index]);
});

api.MapDelete("/{id:int}", (int id) =>
    students.RemoveAll(x => x.Id == id) > 0 ? Results.NoContent() : Results.NotFound())
    .RequireAuthorization("AdminOnly");

app.Run();

// =====================================================================
// Helpers
// =====================================================================

// A JWT is header.payload.signature. The payload carries the claims;
// the signature (HMAC-SHA256 with our key) proves nobody changed them.
string CreateAccessToken(User user)
{
    var descriptor = new SecurityTokenDescriptor
    {
        Issuer = issuer,
        Audience = audience,
        Subject = new ClaimsIdentity(new[]
        {
            new Claim("sub", user.Id.ToString()),
            new Claim("name", user.Username),
            new Claim("role", user.Role),
        }),
        Expires = DateTime.UtcNow.Add(accessTokenLifetime),
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
    };
    return new JsonWebTokenHandler().CreateToken(descriptor);
}

TokenResponse IssueTokens(User user)
{
    var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    refreshTokens[refreshToken] = new RefreshToken(user.Id, DateTime.UtcNow.Add(refreshTokenLifetime));

    return new TokenResponse(CreateAccessToken(user), refreshToken, (int)accessTokenLifetime.TotalSeconds);
}

static string? Validate(StudentInput input)
{
    if (string.IsNullOrWhiteSpace(input.Name))
        return "Name is required.";
    if (string.IsNullOrWhiteSpace(input.Email) || !input.Email.Contains('@'))
        return "A valid email is required.";
    return null;
}

// Types go after the top-level statements.
record Student(int Id, string Name, string Email);
record StudentInput(string Name, string Email);
record User(int Id, string Username, string PasswordHash, string Role);
record Credentials(string Username, string Password);
record RefreshRequest(string RefreshToken);
record RefreshToken(int UserId, DateTime Expires);
record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn);
