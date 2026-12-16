# StudentApi

Reference code for the C# REST API training, built with ASP.NET Core Minimal APIs.

| Branch | Day | What it is |
|---|---|---|
| `main` | Day 2 | Student CRUD API: validation, Swagger |
| `day-3` | Day 3 | Blog API where writing needs a token |
| `day-4` | Day 4 | Sign in with GitHub (OAuth 2.0), authors, CORS, rate limiting, input validation |

## Run

Needs the .NET 8 SDK or later (`dotnet --version`).

```bash
dotnet run
```

Then open http://localhost:5050/swagger, or send the requests in `StudentApi.http`.

## Day 4

All of it is in `Program.cs`. Data still lives in in-memory lists.

### Sign in with GitHub

1. On GitHub: Settings → Developer settings → OAuth Apps → New OAuth App.
   - Homepage URL: `http://localhost:5050`
   - Authorization callback URL: `http://localhost:5050/callback`
2. Copy the Client ID, generate a Client secret, and store both as user-secrets (never in the code or in git):

   ```bash
   dotnet user-secrets set "GitHub:ClientId" "<your client id>"
   dotnet user-secrets set "GitHub:ClientSecret" "<your client secret>"
   ```

3. Run the app and open http://localhost:5050/login in a browser. After you approve on GitHub you get back `{ value, expireAt, user }`: use `value` as `Authorization: Bearer <value>`.

If the app runs on another address, register that callback URL on GitHub and set `GitHub:RedirectUri` to it.

Without a GitHub app, use the development login: `POST /tokens?user=ali`. It only exists when `ASPNETCORE_ENVIRONMENT` is `Development`, which `dotnet run` sets through `Properties/launchSettings.json`.

### Endpoints

| Method and URL | Who | Success | Errors |
|---|---|---|---|
| `GET /login` | anyone | 302 to GitHub | |
| `GET /callback?code&state` | GitHub sends the browser here | 200 `{ value, expireAt, user }` | 400 unknown state, 401 |
| `POST /tokens?user=ali` | Development only | 200 | |
| `DELETE /tokens` | logged in | 204 (log out) | 401 |
| `GET /me` | logged in | 200 `{ user }` | 401 |
| `GET /blogs`, `GET /blogs/{id}` | anyone | 200 | 404 |
| `POST /blogs` | logged in | 201, you are the author | 400, 401, 429 |
| `PUT /blogs/{id}` | the author | 200 | 400, 401, 403, 404, 429 |
| `DELETE /blogs/{id}` | the author | 204 | 401, 403, 404, 429 |

### Security in the code

- **CORS:** browsers may call the API only from `http://localhost:3000`.
- **Rate limiting:** writes allow 10 requests every 10 seconds (shared by all callers), then 429.
- **Input validation:** title 1–100 characters, body 1–5000 characters, otherwise 400.
- **Secrets:** read from configuration (user-secrets locally, environment variables on a server).
- **OAuth state:** `/callback` only accepts a `state` that `/login` created, which blocks forged callbacks.
