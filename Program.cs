// Day 4: the Day 3 blog API, now with
//   1. "Sign in with GitHub" (OAuth 2.0 Authorization Code flow, written by hand)
//   2. Authors: only the author of a blog may edit or delete it (403)
//   3. Security basics: CORS, rate limiting, input validation, secrets out of the code
// Everything is still kept in memory.

using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient();

// CORS: only this web page may call the API from a browser
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins("http://localhost:3000")
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Rate limiting: at most 10 requests every 10 seconds, then 429 Too Many Requests
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddFixedWindowLimiter("fixed", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromSeconds(10);
    });
});

var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseRateLimiter();

var blogs = new List<Blog>();
var tokens = new List<Token>();
var states = new List<string>();   // OAuth "state" values we sent to GitHub
var nextId = 1;

// Secrets come from configuration (user-secrets or environment variables), never from the code
var clientId = app.Configuration["GitHub:ClientId"];
var clientSecret = app.Configuration["GitHub:ClientSecret"];
var redirectUri = app.Configuration["GitHub:RedirectUri"] ?? "http://localhost:5050/callback";

// The token sent as "Authorization: Bearer <value>"
string TokenOf(HttpRequest request) =>
    request.Headers.Authorization.ToString().Replace("Bearer ", "");

// Who is calling? null = not logged in (unknown or expired token)
string? UserOf(HttpRequest request)
{
    var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    return tokens.Find(t => t.Value == TokenOf(request) && t.ExpireAt > now)?.User;
}

Token NewToken(string user)
{
    var token = new Token(
        Guid.NewGuid().ToString(),
        DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        user);
    tokens.Add(token);
    return token;
}

// Input validation: never trust what the client sends
string? Problem(BlogInput input)
{
    if (string.IsNullOrWhiteSpace(input.Title)) return "Title is required";
    if (input.Title.Length > 100) return "Title must be 100 characters or less";
    if (string.IsNullOrWhiteSpace(input.Body)) return "Body is required";
    if (input.Body.Length > 5000) return "Body must be 5000 characters or less";
    return null;
}

// ---- Sign in with GitHub (OAuth 2.0 Authorization Code flow) ----

// Step 1: send the browser to GitHub's login page
app.MapGet("/login", () =>
{
    if (clientId is null) return Results.Problem("Set GitHub:ClientId and GitHub:ClientSecret first (see README)");
    var state = Guid.NewGuid().ToString();   // protects against forged callbacks (CSRF)
    states.Add(state);
    return Results.Redirect("https://github.com/login/oauth/authorize" +
        $"?client_id={clientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&state={state}");
});

// Step 2: GitHub sends the browser back here with a one-time code
app.MapGet("/callback", async (string code, string state, IHttpClientFactory factory) =>
{
    if (!states.Remove(state)) return Results.BadRequest("Unknown state");
    var http = factory.CreateClient();
    http.DefaultRequestHeaders.UserAgent.ParseAdd("BlogApi");
    http.DefaultRequestHeaders.Accept.ParseAdd("application/json");

    // Step 3: swap the code for a GitHub access token (server to server, with the secret)
    var exchange = await http.PostAsync("https://github.com/login/oauth/access_token",
        new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId!,
            ["client_secret"] = clientSecret!,
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
        }));
    var answer = await exchange.Content.ReadFromJsonAsync<GitHubToken>();
    if (answer?.access_token is null) return Results.Unauthorized();

    // Step 4: ask GitHub who this is
    http.DefaultRequestHeaders.Authorization = new("Bearer", answer.access_token);
    var user = await http.GetFromJsonAsync<GitHubUser>("https://api.github.com/user");

    // Step 5: give the user OUR token, exactly like Day 3
    return Results.Ok(NewToken(user!.login));
});

// Development only: get a token without GitHub, for testing
if (app.Environment.IsDevelopment())
{
    app.MapPost("/tokens", (string user) => NewToken(user));
}

app.MapDelete("/tokens", (HttpRequest request) =>
{
    if (UserOf(request) is null) return Results.Unauthorized();
    tokens.RemoveAll(t => t.Value == TokenOf(request));   // log out
    return Results.NoContent();
});

app.MapGet("/me", (HttpRequest request) =>
    UserOf(request) is { } user ? Results.Ok(new { user }) : Results.Unauthorized());

// ---- Blogs ----

app.MapGet("/blogs", () => blogs);

app.MapGet("/blogs/{id}", (int id) =>
{
    var blog = blogs.Find(b => b.Id == id);
    return blog is null ? Results.NotFound() : Results.Ok(blog);
});

app.MapPost("/blogs", (HttpRequest request, BlogInput input) =>
{
    var user = UserOf(request);
    if (user is null) return Results.Unauthorized();                    // 401: who are you?
    if (Problem(input) is { } error) return Results.BadRequest(error);  // 400: bad input
    var blog = new Blog(nextId++, input.Title, input.Body, user);
    blogs.Add(blog);
    return Results.Created($"/blogs/{blog.Id}", blog);
}).RequireRateLimiting("fixed");

app.MapPut("/blogs/{id}", (HttpRequest request, int id, BlogInput input) =>
{
    var user = UserOf(request);
    if (user is null) return Results.Unauthorized();
    var index = blogs.FindIndex(b => b.Id == id);
    if (index == -1) return Results.NotFound();
    if (blogs[index].Author != user) return Results.StatusCode(403);   // 403: not yours
    if (Problem(input) is { } error) return Results.BadRequest(error);
    blogs[index] = blogs[index] with { Title = input.Title, Body = input.Body };
    return Results.Ok(blogs[index]);
}).RequireRateLimiting("fixed");

app.MapDelete("/blogs/{id}", (HttpRequest request, int id) =>
{
    var user = UserOf(request);
    if (user is null) return Results.Unauthorized();
    var blog = blogs.Find(b => b.Id == id);
    if (blog is null) return Results.NotFound();
    if (blog.Author != user) return Results.StatusCode(403);
    blogs.Remove(blog);
    return Results.NoContent();
}).RequireRateLimiting("fixed");

app.Run();

record Blog(int Id, string Title, string Body, string Author);
record BlogInput(string Title, string Body);
record Token(string Value, long ExpireAt, string User);   // ExpireAt = Unix time in seconds
record GitHubToken(string? access_token);
record GitHubUser(string login);
