namespace TournamentManager.Domain.Finance;

public sealed class ExpenseReceipt
{
    private ExpenseReceipt() { }
    internal ExpenseReceipt(Guid entryId, int revision, string fileName, string mediaType, int size,
        string sha256, string reason, Guid actor, DateTimeOffset at)
    {
        Id = Guid.NewGuid(); EntryId = entryId; Revision = revision; FileName = fileName;
        MediaType = mediaType; Size = size; Sha256 = sha256; Reason = reason; ActorPlayerId = actor; At = at;
    }
    public Guid Id { get; private set; }
    public Guid EntryId { get; private set; }
    public int Revision { get; private set; }
    public string FileName { get; private set; } = "";
    public string MediaType { get; private set; } = "";
    public int Size { get; private set; }
    public string Sha256 { get; private set; } = "";
    public string Reason { get; private set; } = "";
    public Guid ActorPlayerId { get; private set; }
    public DateTimeOffset At { get; private set; }
}
