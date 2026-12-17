using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FitCycle.Infrastructure.Services;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FitCycle.Api.Tests;

/// <summary>
/// Off-site backups: the server emails a zipped consistent snapshot of the DB, and that
/// file can be uploaded back (Admin › Upload copy) to restore on a fresh server.
/// </summary>
public class BackupE2ETests : IClassFixture<FitCycleApiFactory>
{
    private readonly FitCycleApiFactory _factory;

    public BackupE2ETests(FitCycleApiFactory factory) => _factory = factory;

    /// <summary>Captures what would have been emailed.</summary>
    private sealed class FakeEmail : IEmailService
    {
        public List<(string To, string Subject, EmailAttachment? Attachment)> Sent { get; } = new();
        public bool IsConfigured => true;
        public Task SendWelcomeEmailAsync(string toEmail, string username) => Task.CompletedTask;
        public Task SendActivationEmailAsync(string toEmail, string username, string activationUrl) => Task.CompletedTask;
        public Task SendDeployNotificationAsync(string status, string? environment = null) => Task.CompletedTask;
        public Task SendWithAttachmentAsync(string toEmail, string subject, string html, EmailAttachment? attachment)
        {
            Sent.Add((toEmail, subject, attachment));
            return Task.CompletedTask;
        }
    }

    private static async Task<HttpClient> Login(HttpClient client)
    {
        var res = await client.PostAsJsonAsync("/auth/login", new { username = "admin", password = "Admin123!" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static byte[] Unzip(byte[] data)
    {
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        var entry = Assert.Single(zip.Entries);
        Assert.Equal(DatabaseBackupService.ZipEntryName, entry.Name);
        using var input = entry.Open();
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    private static bool IsSqlite(byte[] bytes) =>
        bytes.Length > 16 && System.Text.Encoding.ASCII.GetString(bytes, 0, 15) == "SQLite format 3";

    [Fact]
    public async Task Offsite_Without_Email_Reports_Error_Instead_Of_Pretending()
    {
        var client = await Login(_factory.CreateClient());
        var status = await client.GetFromJsonAsync<JsonElement>("/admin/backup/offsite");
        Assert.False(status.GetProperty("emailConfigured").GetBoolean());

        var res = await client.PostAsync("/admin/backup/offsite", null);
        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }

    [Fact]
    public async Task Offsite_Emails_Zipped_Sqlite_Snapshot_That_Can_Be_Uploaded_Back()
    {
        var fake = new FakeEmail();
        using var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<IEmailService>(_ => fake)));
        var client = await Login(factory.CreateClient());

        var res = await client.PostAsync("/admin/backup/offsite", null);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var sent = Assert.Single(fake.Sent);
        Assert.Contains("@", sent.To);
        Assert.NotNull(sent.Attachment);
        // .zip, never .gz: Brevo rejects .gz attachments.
        Assert.EndsWith(".zip", sent.Attachment!.FileName);
        Assert.True(IsSqlite(Unzip(sent.Attachment.Content)));

        var status = await client.GetFromJsonAsync<JsonElement>("/admin/backup/offsite");
        Assert.Equal(JsonValueKind.String, status.GetProperty("lastSuccessAt").ValueKind);

        // Upload the emailed file back → becomes a restorable backup in the list.
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(sent.Attachment.Content), "file", sent.Attachment.FileName);
        var up = await client.PostAsync("/admin/backup/upload", form);
        Assert.Equal(HttpStatusCode.OK, up.StatusCode);
        using var upDoc = JsonDocument.Parse(await up.Content.ReadAsStringAsync());
        var name = upDoc.RootElement.GetProperty("name").GetString();

        var list = await client.GetFromJsonAsync<JsonElement>("/admin/backups");
        Assert.Contains(list.GetProperty("backups").EnumerateArray(), b => b.GetProperty("name").GetString() == name);
    }

    [Fact]
    public async Task Upload_Rejects_Files_That_Are_Not_Sqlite()
    {
        var client = await Login(_factory.CreateClient());
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("hello, not a database"u8.ToArray()), "file", "fake.db");
        var res = await client.PostAsync("/admin/backup/upload", form);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
