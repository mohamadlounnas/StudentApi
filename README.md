# StudentApi

Reference solution for the C# REST API training: a student CRUD API built with ASP.NET Core Minimal APIs.

| Branch | Day | What it adds |
|---|---|---|
| `main` | Day 2 | CRUD endpoints, validation, Swagger |
| `day-3` | Day 3 | bcrypt password hashing, JWT access tokens, refresh tokens, admin/user roles |

## Run

Needs the .NET 8 SDK or later (`dotnet --version`).

```bash
dotnet run --urls http://localhost:5050
```

Then open http://localhost:5050/swagger, or send the requests in `StudentApi.http`.

## Auth endpoints (Day 3)

| Method and URL | Body | Success | Errors |
|---|---|---|---|
| `POST /api/v1/auth/register` | `{ "username", "password" }` | 201 | 400, 409 |
| `POST /api/v1/auth/login` | `{ "username", "password" }` | 200 `{ accessToken, refreshToken, expiresIn }` | 401 |
| `POST /api/v1/auth/refresh` | `{ "refreshToken" }` | 200, new pair | 401 |
| `POST /api/v1/auth/logout` | `{ "refreshToken" }` | 204 | 401 |
| `GET /api/v1/auth/me` | | 200 | 401 |

The first account registered becomes **admin**; every later one is a **user**.

## Student endpoints

All need `Authorization: Bearer <accessToken>`, or they return 401.

| Operation | Method and URL | Success | Errors |
|---|---|---|---|
| Create | `POST /api/v1/students` | 201 Created | 400, 401 |
| Read all | `GET /api/v1/students` (`?name=` filter) | 200 OK | 401 |
| Read one | `GET /api/v1/students/{id}` | 200 OK | 401, 404 |
| Update | `PUT /api/v1/students/{id}` | 200 OK | 400, 401, 404 |
| Delete (admin only) | `DELETE /api/v1/students/{id}` | 204 No Content | 401, 403, 404 |

In Swagger, log in, copy the `accessToken`, press **Authorize** and paste it.

## Security notes

- The JWT key in `appsettings.json` is for training only. Set your own with the `Jwt__Key` environment variable or `dotnet user-secrets`, at least 32 characters.
- Access tokens last 15 minutes; refresh tokens 7 days and can be used once.
- Users, tokens and students live in memory and reset on restart.
