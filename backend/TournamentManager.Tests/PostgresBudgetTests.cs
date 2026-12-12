using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Clients;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Clients;
using TournamentManager.Domain.Finance;
using Xunit;

namespace TournamentManager.Tests;

public sealed partial class PostgresFinanceTests
{
    private static async Task SetFinanceEnabled(IServiceProvider services, bool enabled)
    {
        using var scope = services.CreateInitialClientScope();
        var directory = scope.ServiceProvider.GetRequiredService<IClientDirectory>();
        var client = (await directory.FindAsync(Client.InitialId, default))!;
        client.SetFinance(enabled, client.Version, Guid.NewGuid(), DateTimeOffset.UtcNow);
        await directory.SaveAsync(client, default);
    }

    [PostgresFact]
    public async Task BudgetHttpFlowRequiresOwnerCsrfEnabledModuleAndExplicitPriceApplication()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        await SetFinanceEnabled(factory.Services, true);
        var path = $"/api/tournaments/{seed.TournamentId}/finance";
        (await owner.PutAsJsonAsync(path, new ConfigureFinance("ARS", 10, 0))).EnsureSuccessStatusCode();
        var command = new SaveTournamentBudget([new("Local", 200), new("Premios", 100)], 8, 10, "", 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsJsonAsync(path + "/budget", command)).StatusCode);
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path + "/budget", command)).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        (await owner.PutAsJsonAsync(path + "/budget", command)).EnsureSuccessStatusCode();
        var saved = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.Equal(10, saved.EntryFee);
        Assert.Equal(0, saved.CashBalance);
        Assert.Equal(41.25m, saved.Budget!.SuggestedEntryFee);
        Assert.Equal(2, saved.Budget.Lines.Count);
        Assert.Equal(seed.OwnerId, saved.Budget.ActorPlayerId);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(path + "/budget", command)).StatusCode);
        (await owner.PostAsJsonAsync(path + "/budget/apply-price", new { expectedBudgetRevision = 1, expectedVersion = saved.Version, entryFee = 0 })).EnsureSuccessStatusCode();
        var applied = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.Equal(41.25m, applied.EntryFee);
        Assert.Equal(2, applied.BudgetHistory!.Count);
        Assert.Equal(10, applied.Budget!.PreviousEntryFee);
        Assert.Equal(41.25m, applied.Budget.AppliedEntryFee);
        Assert.All(applied.BudgetHistory, b => Assert.Equal(300, b.Total));

        await SetFinanceEnabled(factory.Services, false);
        var readOnly = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.False(readOnly.Enabled);
        Assert.Equal(2, readOnly.BudgetHistory!.Count);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(path + "/budget", command with { ExpectedVersion = applied.Version, Reason = "Revisión" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(path + "/budget/apply-price", new ApplyBudgetPrice(2, applied.Version))).StatusCode);
        await SetFinanceEnabled(factory.Services, true);
        (await owner.PostAsJsonAsync(path + "/entries", new RecordFinanceEntry("Payment", seed.PlayerId, 20, "", "Pago", applied.Version))).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(path + "/budget", command with { ExpectedVersion = applied.Version + 1, EstimatedPaidEntries = 4, Reason = "Menos inscripciones estimadas" })).EnsureSuccessStatusCode();
        var revised = (await owner.GetFromJsonAsync<FinanceView>(path))!;
        Assert.Equal(82.5m, revised.Budget!.SuggestedEntryFee);
        Assert.Equal(41.25m, revised.EntryFee);
        Assert.Equal(20, revised.Income);
        Assert.Equal(21.25m, revised.Participants.Single(p => p.Balance.PlayerId == seed.PlayerId).Balance.Due);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(path + "/budget/apply-price", new ApplyBudgetPrice(revised.Budget.Revision, revised.Version))).StatusCode);
        Assert.Equal(3, revised.BudgetHistory!.Count);
    }

    [PostgresTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApplyingBudgetAndFirstPaymentCannotBothCommitFromTheSameVersion(bool paymentFirst)
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        using var a = factory.Services.CreateInitialClientScope(); using var b = factory.Services.CreateInitialClientScope();
        var storeA = a.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var storeB = b.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var apply = TournamentLedger.Create(seed.TournamentId, "ARS", 100);
        apply.SaveBudget([new("Local", 300)], 3, 10, "", apply.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        await storeA.SaveAsync(apply, true, default);
        var payment = (await storeB.FindAsync(seed.TournamentId, default))!;
        apply.ApplyBudgetPrice(1, apply.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        payment.Add("Payment", seed.PlayerId, 50, "", "Pago concurrente", payment.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        if (paymentFirst)
        {
            await storeB.SaveAsync(payment, false, default);
            await Assert.ThrowsAsync<FinanceConflictException>(() => storeA.SaveAsync(apply, false, default));
        }
        else
        {
            await storeA.SaveAsync(apply, false, default);
            await Assert.ThrowsAsync<FinanceConflictException>(() => storeB.SaveAsync(payment, false, default));
        }
        using var check = factory.Services.CreateInitialClientScope();
        var persisted = (await check.ServiceProvider.GetRequiredService<ITournamentFinance>().FindAsync(seed.TournamentId, default))!;
        Assert.Equal(paymentFirst ? 100 : 110, persisted.EntryFee);
        Assert.Equal(paymentFirst ? 50 : 0, persisted.Income);
        Assert.Equal(paymentFirst ? 1 : 2, persisted.Budgets.Count);
        if (paymentFirst) Assert.Throws<FinanceRuleException>(() => persisted.ApplyBudgetPrice(1, persisted.Version, seed.OwnerId, DateTimeOffset.UtcNow));
    }
}
