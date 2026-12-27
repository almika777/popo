namespace Popo.Storage.Entities;

public sealed class RecommendationMonitorEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SettingsJson { get; set; } = "{}";
    public int? MaximumRating { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset? LastCheckedSlot { get; set; }
    public bool LastCheckWasEmpty { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
