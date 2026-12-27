using Popo.Portfolio.Position.Builders;
namespace Popo.Portfolio.Position;

public class PositionBuilderFactory : IPositionBuilderFactory
{
    public IOpenPositionBuilder Get(string? bondType) => bondType switch
    {
        "Облигация с фиксированным (известным) купоном" => new DefaultOpenPositionBuilder(),
        "Фикс с известным купоном" => new DefaultOpenPositionBuilder(),
        "Флоатер" or "Облигация с плавающим купоном" => new FloaterOpenPositionBuilder(),
        "Амортизируемая облигация" => new AmortizingOpenPositionBuilder(),
        "Валютная облигация" or "Валютные облигации" => new CurrencyOpenPositionBuilder(),
        _ => new DefaultOpenPositionBuilder()
    };
}
