using System.Net;
using System.Net.Http.Json;
using MyOrg.Framework;

namespace Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class NotesTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_reports_a_stamped_framework_version()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthShape>("/health", Ct);

        Assert.NotNull(health);
        Assert.Equal("ok", health.Status);

        // "unknown" is what FrameworkInfo falls back to when the assembly carries no
        // informational version — i.e. when the DLLs came from a plain `dotnet build`
        // rather than the image, which means the extract step did not run.
        Assert.NotEqual("unknown", health.Framework);
    }

    [Fact]
    public async Task Responses_are_served_by_the_framework_build_this_assembly_compiled_against()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthShape>("/health", Ct);

        // In-process, so this is close to a tautology — but it is the assertion that
        // fails loudly if the API's output directory ever ends up with a different
        // MyOrg.Framework.dll than the one the test assembly bound to.
        Assert.Equal(FrameworkInfo.Version, health!.Framework);
    }

    [Fact]
    public async Task Posted_notes_round_trip_through_the_framework_envelope()
    {
        var client = factory.CreateClient();
        var text = $"note-{Guid.NewGuid():N}";

        var post = await client.PostAsJsonAsync("/notes", new { text }, Ct);
        post.EnsureSuccessStatusCode();

        var created = await post.Content.ReadFromJsonAsync<EnvelopeShape<NoteShape>>(Ct);
        Assert.NotNull(created);
        Assert.Equal(text, created.Data.Text);
        Assert.NotEqual(0, created.Data.Id);

        // The envelope is framework code doing work — version stamp and IClock — not
        // just a DTO the API could have declared itself.
        Assert.Equal(FrameworkInfo.Version, created.FrameworkVersion);
        Assert.NotEqual(default, created.ServedAt);

        var all = await client.GetFromJsonAsync<EnvelopeShape<List<NoteShape>>>("/notes", Ct);
        Assert.Contains(all!.Data, n => n.Id == created.Data.Id && n.Text == text);
    }

    [Fact]
    public async Task Over_length_notes_are_rejected()
    {
        var post = await factory.CreateClient()
            .PostAsJsonAsync("/notes", new { text = new string('x', 281) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
    }

    private sealed record HealthShape(string Status, string Framework);
    private sealed record EnvelopeShape<T>(T Data, string FrameworkVersion, DateTimeOffset ServedAt);
    private sealed record NoteShape(int Id, string Text);
}
