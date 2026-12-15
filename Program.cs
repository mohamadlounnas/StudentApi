// Day 3: a blog API where anyone can read, but writing needs a token.
// Everything is kept in memory: restart the app and it is empty again.

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();

var blogs = new List<Blog>();
var tokens = new List<Token>();
var nextId = 1;

// The token sent as "Authorization: Bearer <value>"
string TokenOf(HttpRequest request) =>
    request.Headers.Authorization.ToString().Replace("Bearer ", "");

// Logged in = the token is in the list and has not expired
bool IsLoggedIn(HttpRequest request)
{
    var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    return tokens.Any(t => t.Value == TokenOf(request) && t.ExpireAt > now);
}

// ---- Tokens ----

app.MapPost("/tokens", () =>
{
    var token = new Token(
        Guid.NewGuid().ToString(),                               // random value
        DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());  // expires in 1 hour
    tokens.Add(token);
    return token;
});

app.MapDelete("/tokens", (HttpRequest request) =>
{
    if (!IsLoggedIn(request)) return Results.Unauthorized();
    tokens.RemoveAll(t => t.Value == TokenOf(request));          // log out
    return Results.NoContent();
});

// ---- Blogs ----

app.MapGet("/blogs", () => blogs);

app.MapGet("/blogs/{id}", (int id) =>
{
    var blog = blogs.Find(b => b.Id == id);
    return blog is null ? Results.NotFound() : Results.Ok(blog);
});

app.MapPost("/blogs", (HttpRequest request, BlogInput input) =>
{
    if (!IsLoggedIn(request)) return Results.Unauthorized();
    var blog = new Blog(nextId++, input.Title, input.Body);
    blogs.Add(blog);
    return Results.Created($"/blogs/{blog.Id}", blog);
});

app.MapPut("/blogs/{id}", (HttpRequest request, int id, BlogInput input) =>
{
    if (!IsLoggedIn(request)) return Results.Unauthorized();
    var index = blogs.FindIndex(b => b.Id == id);
    if (index == -1) return Results.NotFound();
    blogs[index] = new Blog(id, input.Title, input.Body);
    return Results.Ok(blogs[index]);
});

app.MapDelete("/blogs/{id}", (HttpRequest request, int id) =>
{
    if (!IsLoggedIn(request)) return Results.Unauthorized();
    var removed = blogs.RemoveAll(b => b.Id == id);
    return removed == 0 ? Results.NotFound() : Results.NoContent();
});

app.Run();

record Blog(int Id, string Title, string Body);
record BlogInput(string Title, string Body);
record Token(string Value, long ExpireAt);   // ExpireAt = Unix time in seconds
