using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Popo.Storage.Migrations
{
    /// <inheritdoc />
    public partial class RemoveManualRecommendationPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvestmentStrategySettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvestmentStrategySettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CurrencyId = table.Column<string>(type: "text", nullable: true),
                    ExcludedIssuerIds = table.Column<int[]>(type: "integer[]", nullable: false),
                    FaceUnit = table.Column<string>(type: "text", nullable: true),
                    InstrumentType = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    MaximumMaturityDays = table.Column<int>(type: "integer", nullable: true),
                    MaximumYtm = table.Column<double>(type: "double precision", nullable: false),
                    MinimumMaturityDays = table.Column<int>(type: "integer", nullable: true),
                    MinimumMedianDailyVolume = table.Column<double>(type: "double precision", nullable: false),
                    MinimumRating = table.Column<int>(type: "integer", nullable: false),
                    MinimumYtm = table.Column<double>(type: "double precision", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    OfferWindowDays = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestmentStrategySettings", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "InvestmentStrategySettings",
                columns: new[] { "Id", "CurrencyId", "ExcludedIssuerIds", "FaceUnit", "InstrumentType", "IsActive", "MaximumMaturityDays", "MaximumYtm", "MinimumMaturityDays", "MinimumMedianDailyVolume", "MinimumRating", "MinimumYtm", "Name", "OfferWindowDays", "UpdatedAt" },
                values: new object[] { 1, null, new int[0], null, 0, true, 730, 30.0, 30, 1000.0, 16, 15.0, "Основной", 90, new DateTimeOffset(new DateTime(2026, 8, 15, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });
        }
    }
}
