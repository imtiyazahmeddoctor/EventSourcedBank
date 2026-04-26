using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace EventSourcedBank.Integration.Tests;

[Collection("Api")]
public class AccountFlowTests
{
    private readonly HttpClient _client;

    public AccountFlowTests(ApiFixture fixture) => _client = fixture.Factory.CreateClient();

    [Fact]
    public async Task Full_flow_open_deposit_withdraw_reflects_in_read_model()
    {
        // 1. Open
        var openResp = await _client.PostAsJsonAsync("/accounts",
            new { ownerName = "Imtiyaz Ahmed", currency = "USD" });
        openResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var opened = await openResp.Content.ReadFromJsonAsync<OpenResult>();
        opened!.AccountId.Should().NotBe(Guid.Empty);

        // 2. Deposit
        var depResp = await _client.PostAsJsonAsync($"/accounts/{opened.AccountId}/deposit",
            new { amount = 1000m, currency = "USD", reference = "salary" });
        depResp.EnsureSuccessStatusCode();

        // 3. Withdraw
        var wdrResp = await _client.PostAsJsonAsync($"/accounts/{opened.AccountId}/withdraw",
            new { amount = 250m, currency = "USD", reference = "rent" });
        wdrResp.EnsureSuccessStatusCode();

        // 4. Read model - may take a moment due to eventual consistency
        AccountSummary? summary = null;
        for (var i = 0; i < 20 && (summary is null || summary.Balance != 750m); i++)
        {
            await Task.Delay(200);
            summary = await _client.GetFromJsonAsync<AccountSummary>($"/accounts/{opened.AccountId}");
        }

        summary.Should().NotBeNull();
        summary!.Balance.Should().Be(750m);
        summary.OwnerName.Should().Be("Imtiyaz Ahmed");
    }

    [Fact]
    public async Task Withdraw_with_insufficient_funds_returns_400()
    {
        var open = await _client.PostAsJsonAsync("/accounts",
            new { ownerName = "Broke Owner", currency = "USD" });
        var opened = await open.Content.ReadFromJsonAsync<OpenResult>();

        var resp = await _client.PostAsJsonAsync($"/accounts/{opened!.AccountId}/withdraw",
            new { amount = 100m, currency = "USD", reference = (string?)null });

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private record OpenResult(Guid AccountId);
    private record AccountSummary(Guid AccountId, string OwnerName, decimal Balance, string Currency, bool IsOpen);
}
