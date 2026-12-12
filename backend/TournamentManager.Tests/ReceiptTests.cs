using TournamentManager.Application.Features.Finance;
using TournamentManager.Domain.Finance;
using Xunit;

namespace TournamentManager.Tests;

public sealed class ReceiptTests
{
    [Fact]
    public void ReplacementPreservesHistoryAndDoesNotChangeMoney()
    {
        var actor = Guid.NewGuid();
        var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var expense = ledger.Add("Expense", null, 25, "Local", "Alquiler", ledger.Version, actor, DateTimeOffset.UtcNow);
        var first = ledger.AttachReceipt(expense.Id, "original.pdf", "application/pdf", 10, new string('a', 64), "", ledger.Version, actor, DateTimeOffset.UtcNow);
        Assert.Throws<FinanceRuleException>(() => ledger.AttachReceipt(expense.Id, "nuevo.pdf", "application/pdf", 10, new string('b', 64), "", ledger.Version, actor, DateTimeOffset.UtcNow));
        var second = ledger.AttachReceipt(expense.Id, "nuevo.pdf", "application/pdf", 12, new string('b', 64), "Más legible", ledger.Version, actor, DateTimeOffset.UtcNow);
        Assert.Equal(2, second.Revision); Assert.Equal(1, first.Revision);
        Assert.Equal(2, expense.Receipts.Count); Assert.Equal("original.pdf", first.FileName);
        Assert.Equal(-25, ledger.CashBalance); Assert.Equal(100, ledger.EntryFee);
        Assert.Throws<FinanceConflictException>(() => ledger.AttachReceipt(expense.Id, "x.pdf", "application/pdf", 10, new string('c', 64), "Stale", 2, actor, DateTimeOffset.UtcNow));
        ledger.Void(expense.Id, "Error", ledger.Version, actor, DateTimeOffset.UtcNow);
        Assert.Equal(2, expense.Receipts.Count);
        Assert.Throws<FinanceRuleException>(() => ledger.AttachReceipt(expense.Id, "x.pdf", "application/pdf", 10, new string('c', 64), "Anulado", ledger.Version, actor, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("Payment")]
    [InlineData("Exemption")]
    public void NonExpenseCannotHaveReceipts(string kind)
    {
        var actor = Guid.NewGuid(); var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var entry = ledger.Add(kind, Guid.NewGuid(), 10, "", "Pago", ledger.Version, actor, DateTimeOffset.UtcNow);
        Assert.Throws<FinanceRuleException>(() => ledger.AttachReceipt(entry.Id, "x.pdf", "application/pdf", 10, new string('a', 64), "", ledger.Version, actor, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("../x.pdf")]
    [InlineData("C:\\x.pdf")]
    [InlineData("x\r\ny.pdf")]
    public void UnsafeNamesAreRejected(string name)
    {
        var actor = Guid.NewGuid(); var ledger = TournamentLedger.Create(Guid.NewGuid(), "ARS", 100);
        var entry = ledger.Add("Expense", null, 10, "Local", "Gasto", ledger.Version, actor, DateTimeOffset.UtcNow);
        Assert.Throws<FinanceRuleException>(() => ledger.AttachReceipt(entry.Id, name, "application/pdf", 10, new string('a', 64), "", ledger.Version, actor, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("x.pdf", "application/pdf", "%PDF-1.7\n%%EOF", true)]
    [InlineData("x.pdf", "application/pdf", "<script>bad</script>", false)]
    [InlineData("x.html", "application/pdf", "%PDF-1.7", false)]
    [InlineData("x.pdf", "image/png", "%PDF-1.7", false)]
    [InlineData("x.pdf", "application/pdf", "", false)]
    public void FileTypeRequiresMatchingNameMimeAndSignature(string name, string type, string body, bool valid)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(body);
        if (valid) Assert.Equal(64, ReceiptUpload.Validate(name, type, bytes).Length);
        else Assert.Throws<FinanceRuleException>(() => ReceiptUpload.Validate(name, type, bytes));
    }

    [Fact]
    public void ImageSignaturesAreAccepted()
    {
        Assert.Equal(64, ReceiptUpload.Validate("x.png", "image/png", [137, 80, 78, 71, 13, 10, 26, 10]).Length);
        Assert.Equal(64, ReceiptUpload.Validate("x.jpeg", "image/jpeg", [255, 216, 255, 224]).Length);
    }

    [Fact]
    public async Task StreamIsBoundedEvenWithoutContentLength()
    {
        using var exact = new MemoryStream(new byte[ReceiptUpload.MaxBytes]);
        Assert.Equal(ReceiptUpload.MaxBytes, (await ReceiptUpload.ReadAsync(exact, default)).Length);
        using var large = new MemoryStream(new byte[ReceiptUpload.MaxBytes + 1]);
        await Assert.ThrowsAsync<ReceiptTooLargeException>(() => ReceiptUpload.ReadAsync(large, default));
    }
}
