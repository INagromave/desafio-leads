using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leads.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leads.Api.Tests;

public sealed class LeadEndpointsTests(SqlServerContainer sql) : IAsyncLifetime
{
    private ApiFactory _factory = null!;
    private HttpClient _client = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _factory = new ApiFactory(sql.NewDatabaseConnectionString());
        _client = _factory.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Invited_lists_the_seeded_new_leads_without_contact_details()
    {
        var invited = await GetArrayAsync("/api/leads/invited");

        Assert.Equal([5577421, 5588872, 5600123], invited.Select(lead => lead.GetProperty("id").GetInt32()));
        var bill = invited[0];
        Assert.Equal("Bill", bill.GetProperty("contactFirstName").GetString());
        Assert.Equal(62.00m, bill.GetProperty("price").GetDecimal());
        Assert.Equal("Yanderra", bill.GetProperty("suburb").GetString());
        Assert.False(bill.TryGetProperty("contactEmail", out _));
        Assert.False(bill.TryGetProperty("contactPhoneNumber", out _));
    }

    [Fact]
    public async Task Accepting_above_500_moves_the_lead_charges_the_discount_and_emails_sales()
    {
        var response = await _client.PostAsync(new Uri("/api/leads/5600123/accept", UriKind.Relative), null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.DoesNotContain(5600123, (await GetArrayAsync("/api/leads/invited")).Select(lead => lead.GetProperty("id").GetInt32()));
        var accepted = Assert.Single(await GetArrayAsync("/api/leads/accepted"), lead => lead.GetProperty("id").GetInt32() == 5600123);
        Assert.Equal(675.00m, accepted.GetProperty("price").GetDecimal());
        Assert.Equal("Daniel Harris", accepted.GetProperty("contactFullName").GetString());
        Assert.Equal("daniel.harris@mailinator.com", accepted.GetProperty("contactEmail").GetString());

        // The hosted subscription processor delivers the e-mail shortly after the commit.
        var emailFile = Path.Combine(_factory.EmailDirectory, "lead-5600123-accepted.txt");
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!File.Exists(emailFile) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100, Ct);
        }

        var email = await File.ReadAllTextAsync(emailFile, Ct);
        Assert.StartsWith("To: vendas@test.com", email, StringComparison.Ordinal);
        Assert.Contains("USD 675.00 (offered at USD 750.00", email, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Declining_removes_the_lead_from_invited_without_accepting_it()
    {
        var response = await _client.PostAsync(new Uri("/api/leads/5588872/decline", UriKind.Relative), null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(5588872, (await GetArrayAsync("/api/leads/invited")).Select(lead => lead.GetProperty("id").GetInt32()));
        Assert.DoesNotContain(5588872, (await GetArrayAsync("/api/leads/accepted")).Select(lead => lead.GetProperty("id").GetInt32()));
    }

    [Theory]
    [InlineData("/api/leads/5141895/accept", HttpStatusCode.Conflict, "Lead.NotPending")] // seeded as accepted
    [InlineData("/api/leads/5141895/decline", HttpStatusCode.Conflict, "Lead.NotPending")]
    [InlineData("/api/leads/999/accept", HttpStatusCode.NotFound, "Lead.NotFound")]
    [InlineData("/api/leads/0/decline", HttpStatusCode.BadRequest, "Request.Invalid")]
    public async Task Failures_come_back_as_problem_details_with_a_stable_code(string url, HttpStatusCode status, string code)
    {
        var response = await _client.PostAsync(new Uri(url, UriKind.Relative), null, Ct);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task Pages_are_followed_with_the_cursor_until_it_is_null()
    {
        var first = await _client.GetFromJsonAsync<JsonElement>("/api/leads/invited?limit=2", Ct);
        Assert.Equal(2, first.GetProperty("items").GetArrayLength());

        var cursor = first.GetProperty("nextCursor").GetString();
        var second = await _client.GetFromJsonAsync<JsonElement>($"/api/leads/invited?limit=2&cursor={cursor}", Ct);
        Assert.Equal(5600123, Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);

        var invalid = await _client.GetAsync(new Uri("/api/leads/accepted?cursor=garbage", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task OpenApi_documents_the_failures()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Ct);
        string[] StatusesOf(string path, string method) =>
            [.. document.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses").EnumerateObject().Select(r => r.Name).Order()];

        Assert.Equal(["200", "400"], StatusesOf("/api/leads/invited", "get"));
        Assert.Equal(["204", "400", "404", "409"], StatusesOf("/api/leads/{id}/accept", "post"));
        Assert.Equal(["204", "400", "404", "409"], StatusesOf("/api/leads/{id}/decline", "post"));
    }

    [Fact]
    public async Task Health_reports_the_database_reachable()
    {
        var response = await _client.GetAsync(new Uri("/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Health_is_degraded_but_still_200_while_a_notification_is_parked()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<LeadsDbContext>().Database.ExecuteSqlRawAsync(
                "INSERT INTO ParkedEvents (Subscription, Position, Error, ParkedAt) VALUES (N'notifications', 1, N'x', SYSDATETIMEOFFSET())",
                Ct);
        }

        var response = await _client.GetAsync(new Uri("/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Degraded", await response.Content.ReadAsStringAsync(Ct));
    }

    private async Task<JsonElement[]> GetArrayAsync(string url)
    {
        var response = await _client.GetAsync(new Uri(url, UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return [.. body.GetProperty("items").EnumerateArray()];
    }
}
