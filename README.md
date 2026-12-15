# StudentApi

Reference code for the C# REST API training, built with ASP.NET Core Minimal APIs.

| Branch | Day | What it is |
|---|---|---|
| `main` | Day 2 | Student CRUD API: validation, Swagger |
| `day-3` | Day 3 | Blog API secured with a `tokens` table in SQLite |

## Run

Needs the .NET 8 SDK or later (`dotnet --version`).

```bash
dotnet run --urls http://localhost:5050
```

Then open http://localhost:5050/swagger, or send the requests in `StudentApi.http`. The database is a file, `blog.db`, created on first run.

## Day 3: the two tables

```sql
CREATE TABLE blogs  (id INTEGER PRIMARY KEY AUTOINCREMENT, title TEXT NOT NULL, body TEXT NOT NULL);
CREATE TABLE tokens (value TEXT PRIMARY KEY, expireAt INTEGER NOT NULL);  -- Unix time in seconds
```

## Endpoints

| Method and URL | Token? | Success | Errors |
|---|---|---|---|
| `POST /api/v1/tokens` | no | 201 `{ value, expireAt }` | |
| `DELETE /api/v1/tokens` | **yes** | 204, deletes the token you sent | 401 |
| `GET /api/v1/blogs` | no | 200 | |
| `GET /api/v1/blogs/{id}` | no | 200 | 404 |
| `POST /api/v1/blogs` | **yes** | 201 | 400, 401 |
| `PUT /api/v1/blogs/{id}` | **yes** | 200 | 400, 401, 404 |
| `DELETE /api/v1/blogs/{id}` | **yes** | 204 | 401, 404 |

Send the token as `Authorization: Bearer <value>`. A token works while it is in the `tokens` table and `expireAt` is later than now; deleting it logs out at once.

In Swagger: run `POST /api/v1/tokens`, copy `value`, press **Authorize** and paste it.

## What this example leaves out on purpose

Anyone can create a token here, to keep the example small. In a real API, `POST /tokens` would first check a username and a bcrypt-hashed password, and the token would belong to that user.
