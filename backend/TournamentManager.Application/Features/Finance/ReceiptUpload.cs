using System.Security.Cryptography;
using TournamentManager.Domain.Finance;

namespace TournamentManager.Application.Features.Finance;

public sealed class ReceiptTooLargeException() : Exception("El comprobante supera los 5 MB permitidos.");
public sealed record ReceiptDownload(ExpenseReceipt Receipt, byte[] Content);

public static class ReceiptUpload
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public static async Task<byte[]> ReadAsync(Stream source, CancellationToken ct)
    {
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, MaxBytes + 1 - (int)target.Length)), ct)) > 0)
        {
            if (target.Length + read > MaxBytes) throw new ReceiptTooLargeException();
            target.Write(buffer, 0, read);
        }
        return target.ToArray();
    }
    public static string Validate(string fileName, string? mediaType, byte[] content)
    {
        if (content.Length > MaxBytes) throw new ReceiptTooLargeException();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var bytes = content.AsSpan();
        var valid = mediaType switch
        {
            "application/pdf" => extension == ".pdf" && bytes.StartsWith("%PDF-"u8),
            "image/png" => extension == ".png" && bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            "image/jpeg" => extension is ".jpg" or ".jpeg" && bytes.StartsWith(new byte[] { 255, 216, 255 }),
            _ => false
        };
        if (!valid) throw new FinanceRuleException("El nombre, tipo y cabecera del archivo deben corresponder a PDF, JPG o PNG.");
        return Convert.ToHexString(SHA256.HashData(content));
    }
}
