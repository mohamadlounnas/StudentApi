# StudentApi

Reference code for the C# REST API training, built with ASP.NET Core Minimal APIs.

| Branch | Day | What it is |
|---|---|---|
| `main` | Day 2 | Student CRUD API: validation, Swagger |
| `day-3` | Day 3 | Blog API where writing needs a token |

## Run

Needs the .NET 8 SDK or later (`dotnet --version`).

```bash
dotnet run --urls http://localhost:5050
```

Then open http://localhost:5050/swagger, or send the requests in `StudentApi.http`.

## Day 3

All of it is in `Program.cs`. Data lives in two in-memory lists and is gone when the app stops.

```csharp
record Blog(int Id, string Title, string Body);
record Token(string Value, long ExpireAt);   // ExpireAt = Unix time in seconds
```

| Method and URL | Needs a token? | Success | Errors |
|---|---|---|---|
| `POST /tokens` | no | 200 `{ value, expireAt }` | |
| `DELETE /tokens` | yes: deletes it (log out) | 204 | 401 |
| `GET /blogs` | no | 200 | |
| `GET /blogs/{id}` | no | 200 | 404 |
| `POST /blogs` | yes | 201 | 401 |
| `PUT /blogs/{id}` | yes | 200 | 401, 404 |
| `DELETE /blogs/{id}` | yes | 204 | 401, 404 |

Send the token as `Authorization: Bearer <value>`. A token works while it is in the list and `expireAt` is later than now.

Anyone can create a token here, to keep the example small. A real API would check a username and password first.
