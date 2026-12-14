# StudentApi

Reference solution for Day 2 of the C# training: a student CRUD API built with ASP.NET Core Minimal APIs.

## Run

Needs the .NET 8 SDK or later (`dotnet --version`).

```bash
dotnet run --urls http://localhost:5050
```

Then open http://localhost:5050/swagger, or send the requests in `StudentApi.http`.

## Endpoints

| Operation | Method and URL | Success | Errors |
|---|---|---|---|
| Create | `POST /api/v1/students` | 201 Created | 400 |
| Read all | `GET /api/v1/students` (`?name=` filter) | 200 OK | |
| Read one | `GET /api/v1/students/{id}` | 200 OK | 404 |
| Update | `PUT /api/v1/students/{id}` | 200 OK | 400, 404 |
| Delete | `DELETE /api/v1/students/{id}` | 204 No Content | 404 |

Data lives in memory and resets on restart. The last hands-on step swaps the list for SQLite (`Microsoft.Data.Sqlite`).
