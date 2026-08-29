using MyOrg.Framework;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFrameworkDefaults();

builder.Services.AddSingleton(sp =>
{
    var cs = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")
             ?? throw new InvalidOperationException("ConnectionStrings:Default is required.");
    return new NpgsqlDataSourceBuilder(cs).Build();
});

var app = builder.Build();

// Bounded retry rather than a crash. Postgres is routinely still starting when the API
// container comes up — a cold DB alongside it in the same run, or a sidecar in k8s — and
// "the database was four seconds late" should not be a deployment failure. Without this,
// the pipeline's smoke check is really testing a startup race rather than the image.
var db = app.Services.GetRequiredService<NpgsqlDataSource>();
for (var attempt = 1; ; attempt++)
{
    try
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(
            """
            CREATE TABLE IF NOT EXISTS notes (
                id   SERIAL PRIMARY KEY,
                text TEXT NOT NULL
            )
            """, conn);
        await cmd.ExecuteNonQueryAsync();
        break;
    }
    catch (NpgsqlException) when (attempt < 15)
    {
        app.Logger.LogWarning("Database not ready (attempt {Attempt}), retrying…", attempt);
        await Task.Delay(TimeSpan.FromSeconds(2));
    }
}

app.MapFrameworkHealth();

app.MapPost("/notes", async (NoteInput input, NpgsqlDataSource db, IClock clock) =>
{
    if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 280)
        return Results.BadRequest("text must be 1-280 characters");

    await using var cmd = db.CreateCommand("INSERT INTO notes (text) VALUES ($1) RETURNING id");
    cmd.Parameters.AddWithValue(input.Text);
    var id = (int)(await cmd.ExecuteScalarAsync())!;

    return Results.Ok(clock.Envelope(new Note(id, input.Text)));
});

app.MapGet("/notes", async (NpgsqlDataSource db, IClock clock) =>
{
    var notes = new List<Note>();

    await using var cmd = db.CreateCommand("SELECT id, text FROM notes ORDER BY id");
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        notes.Add(new Note(reader.GetInt32(0), reader.GetString(1)));

    return Results.Ok(clock.Envelope(notes));
});

app.Run();

public sealed record NoteInput(string Text);
public sealed record Note(int Id, string Text);

// WebApplicationFactory<Program> needs a nameable entry point, which top-level
// statements do not give it by default.
public partial class Program;
