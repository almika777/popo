using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Popo.Storage.Migrations
{
    /// <inheritdoc />
    public partial class RemoveArchivedRecommendationMonitors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DELETE FROM "RecommendationMonitorRuns"
                WHERE "MonitorId" IN (
                    SELECT "Id" FROM "RecommendationMonitors" WHERE "IsDeleted" = TRUE);

                DELETE FROM "RecommendationMonitors" WHERE "IsDeleted" = TRUE;
                """);

            migrationBuilder.DropIndex(
                name: "IX_RecommendationMonitors_IsActive_IsDeleted",
                table: "RecommendationMonitors");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "RecommendationMonitors");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationMonitors_IsActive",
                table: "RecommendationMonitors",
                column: "IsActive");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RecommendationMonitors_IsActive",
                table: "RecommendationMonitors");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "RecommendationMonitors",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationMonitors_IsActive_IsDeleted",
                table: "RecommendationMonitors",
                columns: new[] { "IsActive", "IsDeleted" });
        }
    }
}
