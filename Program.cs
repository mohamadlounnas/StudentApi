// Day 3 example: a blog API secured with tokens stored in a database table.
//
//   tokens  POST   /api/v1/tokens          create a token (valid 1 hour)
//           DELETE /api/v1/tokens          delete the current token (log out)
//   blogs   GET    /api/v1/blogs           anyone
//           GET    /api/v1/blogs/{id}      anyone
//           POST   /api/v1/blogs           needs a token
//           PUT    /api/v1/blogs/{id}      needs a token
//           DELETE /api/v1/blogs/{id}      needs a token
//
// Send the token as:  Authorization: Bearer <value>

using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Adds an Authorize button to Swagger: paste a token value there.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Paste the value from POST /api/v1/tokens",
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

// ---------------------------------------------------------------------
// Database: one SQLite file with two tables
// ---------------------------------------------------------------------
SqliteConnection Db() => new("Data Source=blog.db");

using (var db = Db())
{
    db.Execute("""
        CREATE TABLE IF NOT EXISTS blogs (
            id    INTEGER PRIMARY KEY AUTOINCREMENT,
            title TEXT NOT NULL,
            body  TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS tokens (
            value    TEXT PRIMARY KEY,
            expireAt INTEGER NOT NULL  -- Unix time in seconds
        );
        """);
}

// ---------------------------------------------------------------------
// Tokens: create and delete only
// ---------------------------------------------------------------------
var tokens = app.MapGroup("/api/v1/tokens");

tokens.MapPost("/", () =>
{
    var token = new Token(
        Value: Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),     // 64 random hex characters
        ExpireAt: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());   // now + 1 hour

    using var db = Db();
    db.Execute("INSERT INTO tokens (value, expireAt) VALUES (@Value, @ExpireAt)", token);
    return Results.Created($"/api/v1/tokens/{token.Value}", token);
});

// Log out: delete the token this request was sent with.
tokens.MapDelete("/", (HttpRequest request) =>
{
    var value = request.Headers.Authorization.ToString()["Bearer ".Length..];  // RequireToken checked it

    using var db = Db();
    db.Execute("DELETE FROM tokens WHERE value = @value", new { value });
    return Results.NoContent();
}).AddEndpointFilter(RequireToken);

// ---------------------------------------------------------------------
// Blogs: reading is public, writing needs a valid token
// ---------------------------------------------------------------------
var blogs = app.MapGroup("/api/v1/blogs");

blogs.MapGet("/", () =>
{
    using var db = Db();
    return db.Query<Blog>("SELECT id, title, body FROM blogs");
});

blogs.MapGet("/{id:long}", (long id) =>
{
    using var db = Db();
    var blog = db.QuerySingleOrDefault<Blog>("SELECT id, title, body FROM blogs WHERE id = @id", new { id });
    return blog is null ? Results.NotFound() : Results.Ok(blog);
});

blogs.MapPost("/", (BlogInput input) =>
{
    if (string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.Body))
        return Results.BadRequest("Title and body are required.");

    using var db = Db();
    var id = db.ExecuteScalar<long>(
        "INSERT INTO blogs (title, body) VALUES (@Title, @Body) RETURNING id", input);
    return Results.Created($"/api/v1/blogs/{id}", new Blog(id, input.Title, input.Body));
}).AddEndpointFilter(RequireToken);

blogs.MapPut("/{id:long}", (long id, BlogInput input) =>
{
    if (string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.Body))
        return Results.BadRequest("Title and body are required.");

    using var db = Db();
    var updated = db.Execute(
        "UPDATE blogs SET title = @Title, body = @Body WHERE id = @id",
        new { id, input.Title, input.Body });
    return updated > 0 ? Results.Ok(new Blog(id, input.Title, input.Body)) : Results.NotFound();
}).AddEndpointFilter(RequireToken);

blogs.MapDelete("/{id:long}", (long id) =>
{
    using var db = Db();
    var deleted = db.Execute("DELETE FROM blogs WHERE id = @id", new { id });
    return deleted > 0 ? Results.NoContent() : Results.NotFound();
}).AddEndpointFilter(RequireToken);

app.Run();

// ---------------------------------------------------------------------
// The guard: runs before an endpoint and returns 401 unless the request
// carries a token that is in the table and not expired.
// ---------------------------------------------------------------------
async ValueTask<object?> RequireToken(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
{
    var header = context.HttpContext.Request.Headers.Authorization.ToString();  // "Bearer 3F9A..."
    var value = header.StartsWith("Bearer ") ? header["Bearer ".Length..] : "";
    var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    using var db = Db();
    var valid = db.ExecuteScalar<long>(
        "SELECT COUNT(*) FROM tokens WHERE value = @value AND expireAt > @now",
        new { value, now }) > 0;

    return valid ? await next(context) : Results.Unauthorized();
}

record Blog(long Id, string Title, string Body);
record BlogInput(string Title, string Body);
record Token(string Value, long ExpireAt);
