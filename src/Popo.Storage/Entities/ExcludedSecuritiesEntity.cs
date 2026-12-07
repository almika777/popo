namespace Popo.Storage.Entities;

public sealed class ExcludedSecuritiesEntity
{
    public int Id { get; set; }
    public string[] SecurityIds { get; set; } = [];
}
