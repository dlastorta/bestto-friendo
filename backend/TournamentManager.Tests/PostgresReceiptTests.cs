using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Finance;
using TournamentManager.Infrastructure.Persistence;
using Xunit;

namespace TournamentManager.Tests;

public sealed partial class PostgresFinanceTests
{
    private static readonly byte[] ReceiptPdf = "%PDF-1.7\nreceipt test\n%%EOF"u8.ToArray();
    internal static HttpRequestMessage ReceiptRequest(string path, int version, string reason = "", byte[]? bytes = null, string name = "ticket.pdf")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(bytes ?? ReceiptPdf) };
        request.Content.Headers.ContentType = new("application/pdf");
        request.Headers.Add("X-Finance-Version", version.ToString());
        request.Headers.Add("X-Receipt-Name", Uri.EscapeDataString(name));
        request.Headers.Add("X-Receipt-Reason", Uri.EscapeDataString(reason));
        return request;
    }

    [PostgresFact]
    public async Task ReceiptsArePrivateVersionedAndRemainReadableAfterVoidingOrDisabling()
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        await SetFinanceEnabled(factory.Services, true);
        var path = $"/api/tournaments/{seed.TournamentId}/finance";
        (await owner.PutAsJsonAsync(path, new ConfigureFinance("ARS", 100, 0))).EnsureSuccessStatusCode();
        var recorded = await owner.PostAsJsonAsync(path + "/entries", new RecordFinanceEntry("Expense", null, 25, "Local", "Alquiler", 1));
        recorded.EnsureSuccessStatusCode();
        var initial = (await recorded.Content.ReadFromJsonAsync<FinanceView>())!;
        var entry = initial.Entries.Single(); var uploads = path + $"/entries/{entry.Id}/receipts";
        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.SendAsync(ReceiptRequest(uploads, 2))).StatusCode);
        await IdentityTestSupport.SetCsrfAsync(owner);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.SendAsync(ReceiptRequest(uploads, 2, bytes: "<html>bad</html>"u8.ToArray()))).StatusCode);
        var uploaded = await owner.SendAsync(ReceiptRequest(uploads, 2)); uploaded.EnsureSuccessStatusCode();
        var first = (await uploaded.Content.ReadFromJsonAsync<FinanceView>())!;
        var receipt = first.Entries.Single().Receipts!.Single();
        Assert.Equal(seed.OwnerId, receipt.ActorPlayerId); Assert.Equal(ReceiptPdf.Length, receipt.Size);
        Assert.Equal(-25, first.CashBalance); Assert.Equal(100, first.EntryFee);
        var downloadPath = uploads + $"/{receipt.Id}";
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(downloadPath)).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            var account = (await db.Players.SingleAsync(p => p.Id == seed.PlayerId)).AccountId!.Value;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(account.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync(downloadPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.SendAsync(ReceiptRequest(uploads, 3))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.SendAsync(ReceiptRequest(uploads, 2, "Stale"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.SendAsync(ReceiptRequest(uploads, 3))).StatusCode);
        var large = new byte[2 * 1024 * 1024]; ReceiptPdf.CopyTo(large, 0);
        var replaced = await owner.SendAsync(ReceiptRequest(uploads, 3, "Mejor copia", large, "ticket nuevo.pdf")); replaced.EnsureSuccessStatusCode();
        var revisions = (await replaced.Content.ReadFromJsonAsync<FinanceView>())!.Entries.Single().Receipts!;
        Assert.Equal(2, revisions.Count); Assert.Equal(2, revisions.First().Revision);
        (await owner.PostAsJsonAsync(path + $"/entries/{entry.Id}/void", new VoidFinanceEntry("Error de gasto", 4))).EnsureSuccessStatusCode();
        await SetFinanceEnabled(factory.Services, false);
        var download = await owner.GetAsync(downloadPath); download.EnsureSuccessStatusCode();
        Assert.Equal(ReceiptPdf, await download.Content.ReadAsByteArrayAsync());
        Assert.True(download.Headers.CacheControl!.NoStore);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(large, await owner.GetByteArrayAsync(uploads + $"/{revisions.First().Id}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.SendAsync(ReceiptRequest(uploads, 5, "No permitido"))).StatusCode);
        using (var scope = factory.Services.CreateInitialClientScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
            var account = (await db.Players.SingleAsync(p => p.Id == seed.OwnerId)).AccountId!.Value;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            Assert.True((await users.RemoveFromRoleAsync((await users.FindByIdAsync(account.ToString()))!, "TournamentOrganizer")).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(downloadPath)).StatusCode);
    }

    [PostgresTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReceiptAndVoidConflictWithoutOrphanedBytes(bool receiptFirst)
    {
        using var factory = AccountTestFactory.Create();
        using var owner = factory.CreateClient(); using var player = factory.CreateClient();
        var seed = await PostgresTournamentStartTests.Seed(factory, owner, player);
        using var a = factory.Services.CreateInitialClientScope(); using var b = factory.Services.CreateInitialClientScope();
        var storeA = a.ServiceProvider.GetRequiredService<ITournamentFinance>(); var storeB = b.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var ledger = TournamentLedger.Create(seed.TournamentId, "ARS", 100);
        var entry = ledger.Add("Expense", null, 10, "Local", "Gasto", ledger.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        await storeA.SaveAsync(ledger, true, default);
        var other = (await storeB.FindAsync(seed.TournamentId, default))!;
        var receipt = ledger.AttachReceipt(entry.Id, "x.pdf", "application/pdf", ReceiptPdf.Length,
            ReceiptUpload.Validate("x.pdf", "application/pdf", ReceiptPdf), "", ledger.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        other.Void(entry.Id, "Anulación concurrente", other.Version, seed.OwnerId, DateTimeOffset.UtcNow);
        if (receiptFirst)
        {
            await storeA.SaveReceiptAsync(ledger, receipt, ReceiptPdf, default);
            await Assert.ThrowsAsync<FinanceConflictException>(() => storeB.SaveAsync(other, false, default));
        }
        else
        {
            await storeB.SaveAsync(other, false, default);
            await Assert.ThrowsAsync<FinanceConflictException>(() => storeA.SaveReceiptAsync(ledger, receipt, ReceiptPdf, default));
        }
        using var check = factory.Services.CreateInitialClientScope(); var store = check.ServiceProvider.GetRequiredService<ITournamentFinance>();
        var saved = (await store.FindAsync(seed.TournamentId, default))!;
        Assert.Equal(receiptFirst ? 1 : 0, saved.Entries.Single().Receipts.Count);
        Assert.Equal(receiptFirst, saved.Entries.Single().VoidedAt is null);
        Assert.Equal(receiptFirst, await store.ReadReceiptAsync(receipt.Id, default) is not null);
    }
}
