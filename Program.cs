// Day 2 reference solution: a student CRUD API with Minimal APIs.
// Matches the deck: /api/v1/students, the CRUD table's status codes,
// validation on create/update, and Swagger at /swagger.

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => "Hello, World!");

// In-memory store. Step 5 of the hands-on replaces this with SQLite.
var students = new List<Student>
{
    new(1, "Ali", "ali@example.com"),
};
var nextId = 2;

var api = app.MapGroup("/api/v1/students");

// Read all (optionally filtered by ?name=)
api.MapGet("/", (string? name) =>
    name is null
        ? students
        : students.Where(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList());

// Read one
api.MapGet("/{id:int}", (int id) =>
{
    var student = students.Find(x => x.Id == id);
    return student is null ? Results.NotFound() : Results.Ok(student);
});

// Create: the server assigns the id, so clients cannot create duplicates.
api.MapPost("/", (StudentInput input) =>
{
    var error = Validate(input);
    if (error is not null)
        return Results.BadRequest(error);

    var student = new Student(nextId++, input.Name, input.Email);
    students.Add(student);
    return Results.Created($"/api/v1/students/{student.Id}", student);
});

// Update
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

// Delete
api.MapDelete("/{id:int}", (int id) =>
    students.RemoveAll(x => x.Id == id) > 0 ? Results.NoContent() : Results.NotFound());

app.Run();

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
