using Popo.Core.Enums;

namespace Popo.Storage.Entities;

public class BondRatingEntity
{
    public string Isin { get; set; } = null!;

    public CreditRating? Acra { get; set; }
    public CreditRating? Expert { get; set; }
    public CreditRating? NRA { get; set; }
    public CreditRating? NKR { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

