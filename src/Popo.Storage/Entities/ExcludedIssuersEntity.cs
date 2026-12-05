namespace Popo.Storage.Entities;

public sealed class ExcludedIssuersEntity
{
    public int Id { get; set; }
    public int[] IssuerIds { get; set; } = [];
}
