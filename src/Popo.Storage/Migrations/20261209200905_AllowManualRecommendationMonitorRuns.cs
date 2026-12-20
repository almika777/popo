using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Popo.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AllowManualRecommendationMonitorRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RecommendationMonitorRuns_MonitorId_ScheduledSlot",
                table: "RecommendationMonitorRuns");

            migrationBuilder.AddColumn<bool>(
                name: "IsManual",
                table: "RecommendationMonitorRuns",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationMonitorRuns_MonitorId_ScheduledSlot",
                table: "RecommendationMonitorRuns",
                columns: new[] { "MonitorId", "ScheduledSlot" },
                unique: true,
                filter: "\"IsManual\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RecommendationMonitorRuns_MonitorId_ScheduledSlot",
                table: "RecommendationMonitorRuns");

            migrationBuilder.DropColumn(
                name: "IsManual",
                table: "RecommendationMonitorRuns");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationMonitorRuns_MonitorId_ScheduledSlot",
                table: "RecommendationMonitorRuns",
                columns: new[] { "MonitorId", "ScheduledSlot" },
                unique: true);
        }
    }
}
