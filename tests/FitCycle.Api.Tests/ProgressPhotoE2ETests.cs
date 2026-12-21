using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FitCycle.Api.Tests;

/// <summary>
/// Progress photos are private body pictures: upload/list/view/delete work for the owner,
/// nobody else can see them, they are never served from the public /uploads folder, and
/// deleting the user removes the files.
/// </summary>
public class ProgressPhotoE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;

    public ProgressPhotoE2ETests(FitCycleApiFactory factory) => _factory = factory;

    // Smallest valid-looking JPEG/PNG headers are enough: the server checks magic bytes.
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0xFF, 0xD9];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private static async Task<HttpClient> Login(HttpClient client, string username, string password)
    {
        var res = await client.PostAsJsonAsync("/auth/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<(int Id, string Username, string Password)> CreateUser(HttpClient admin)
    {
        var username = "u" + Guid.NewGuid().ToString("N")[..10];
        const string password = "Passw0rd!x";
        var res = await admin.PostAsJsonAsync("/users", new { username, email = $"{username}@test.local", password, role = "Standard" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return (doc.RootElement.GetProperty("id").GetInt32(), username, password);
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient client, byte[] image, string pose = "front", string takenAt = "2026-12-01", byte[]? thumb = null)
    {
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(image), "image", "photo.jpg" },
            { new StringContent(pose), "pose" },
            { new StringContent(takenAt), "takenAt" },
        };
        if (thumb != null) form.Add(new ByteArrayContent(thumb), "thumb", "thumb.jpg");
        return await client.PostAsync("/progress-photos", form);
    }

    [Fact]
    public async Task Owner_can_upload_list_view_and_delete()
    {
        var admin = await Login(_factory.CreateClient(), "admin", "Admin123!");
        var (_, username, password) = await CreateUser(admin);
        var client = await Login(_factory.CreateClient(), username, password);

        var up = await Upload(client, Jpeg, "side", "2026-11-30", thumb: Png);
        Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        using var created = JsonDocument.Parse(await up.Content.ReadAsStringAsync());
        var id = created.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("side", created.RootElement.GetProperty("pose").GetString());

        var list = await client.GetFromJsonAsync<JsonElement>("/progress-photos");
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetInt32());
        Assert.StartsWith("2026-11-30", item.GetProperty("takenAt").GetString());

        var full = await client.GetAsync($"/progress-photos/{id}/image");
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        Assert.Equal("image/jpeg", full.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Jpeg, await full.Content.ReadAsByteArrayAsync());
        Assert.Contains("private", full.Headers.CacheControl?.ToString() ?? "");

        var small = await client.GetAsync($"/progress-photos/{id}/image?thumb=true");
        Assert.Equal("image/png", small.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/progress-photos/{id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/progress-photos")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/progress-photos/{id}/image")).StatusCode);
    }

    [Fact]
    public async Task Other_users_and_anonymous_cannot_see_or_delete_a_photo()
    {
        var admin = await Login(_factory.CreateClient(), "admin", "Admin123!");
        var owner = await CreateUser(admin);
        var other = await CreateUser(admin);
        var ownerClient = await Login(_factory.CreateClient(), owner.Username, owner.Password);
        var otherClient = await Login(_factory.CreateClient(), other.Username, other.Password);

        var up = await Upload(ownerClient, Jpeg);
        using var created = JsonDocument.Parse(await up.Content.ReadAsStringAsync());
        var id = created.RootElement.GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/progress-photos/{id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.DeleteAsync($"/progress-photos/{id}")).StatusCode);
        Assert.Empty((await otherClient.GetFromJsonAsync<JsonElement>("/progress-photos")).EnumerateArray());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync($"/progress-photos/{id}/image")).StatusCode);

        // Still there for the owner.
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync($"/progress-photos/{id}/image")).StatusCode);
    }

    [Fact]
    public async Task Non_image_upload_is_rejected_and_files_stay_out_of_public_uploads()
    {
        var client = await Login(_factory.CreateClient(), "admin", "Admin123!");
        var bad = await Upload(client, System.Text.Encoding.UTF8.GetBytes("<html>not an image</html>"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var ok = await Upload(client, Jpeg);
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var store = _factory.Services.GetRequiredService<ProgressPhotoStore>();
        Assert.True(Directory.EnumerateFiles(store.Root, "*.img", SearchOption.AllDirectories).Any());
        Assert.DoesNotContain("uploads", store.Root.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }

    [Fact]
    public async Task Deleting_the_user_removes_their_photos_from_disk()
    {
        var admin = await Login(_factory.CreateClient(), "admin", "Admin123!");
        var (userId, username, password) = await CreateUser(admin);
        var client = await Login(_factory.CreateClient(), username, password);
        Assert.Equal(HttpStatusCode.Created, (await Upload(client, Jpeg)).StatusCode);

        var store = _factory.Services.GetRequiredService<ProgressPhotoStore>();
        var userDir = Path.Combine(store.Root, userId.ToString());
        Assert.True(Directory.Exists(userDir));

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/users/{userId}")).StatusCode);
        Assert.False(Directory.Exists(userDir));
    }
}
