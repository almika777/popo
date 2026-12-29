using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Popo.Storage.Migrations;

public partial class RemoveManualRecommendationPresets
{
    // Копируем исключения в той же транзакции, в которой EF удаляет таблицу пресетов.
    public override IReadOnlyList<MigrationOperation> UpOperations =>
    [
        new SqlOperation
        {
            Sql = """
                INSERT INTO "ExcludedIssuers" ("Id", "IssuerIds")
                SELECT 1, array_agg(DISTINCT issuer_id ORDER BY issuer_id)
                FROM "InvestmentStrategySettings"
                CROSS JOIN LATERAL unnest("ExcludedIssuerIds") AS issuers(issuer_id)
                HAVING count(*) > 0
                ON CONFLICT ("Id") DO NOTHING;
                """
        },
        ..base.UpOperations
    ];
}
