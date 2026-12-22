using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Popo.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddPortfolios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PortfolioValuations_Date",
                table: "PortfolioValuations");

            migrationBuilder.DropIndex(
                name: "IX_MoneyMarketFunds_SecId_BoardId",
                table: "MoneyMarketFunds");

            migrationBuilder.AddColumn<int>(
                name: "PortfolioId",
                table: "PortfolioValuations",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "PortfolioId",
                table: "PortfolioTrades",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "PortfolioId",
                table: "PortfolioCashFlows",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "PortfolioId",
                table: "MoneyMarketFunds",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "PortfolioId",
                table: "ClosedPositionSessions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "Portfolios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Portfolios", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Portfolios",
                columns: new[] { "Id", "Name" },
                values: new object[] { 1, "Основной" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioValuations_PortfolioId_Date",
                table: "PortfolioValuations",
                columns: new[] { "PortfolioId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioTrades_PortfolioId",
                table: "PortfolioTrades",
                column: "PortfolioId");

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioCashFlows_PortfolioId",
                table: "PortfolioCashFlows",
                column: "PortfolioId");

            migrationBuilder.CreateIndex(
                name: "IX_MoneyMarketFunds_PortfolioId_SecId_BoardId",
                table: "MoneyMarketFunds",
                columns: new[] { "PortfolioId", "SecId", "BoardId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClosedPositionSessions_PortfolioId",
                table: "ClosedPositionSessions",
                column: "PortfolioId");

            migrationBuilder.AddForeignKey(
                name: "FK_ClosedPositionSessions_Portfolios_PortfolioId",
                table: "ClosedPositionSessions",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MoneyMarketFunds_Portfolios_PortfolioId",
                table: "MoneyMarketFunds",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PortfolioCashFlows_Portfolios_PortfolioId",
                table: "PortfolioCashFlows",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PortfolioTrades_Portfolios_PortfolioId",
                table: "PortfolioTrades",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PortfolioValuations_Portfolios_PortfolioId",
                table: "PortfolioValuations",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClosedPositionSessions_Portfolios_PortfolioId",
                table: "ClosedPositionSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_MoneyMarketFunds_Portfolios_PortfolioId",
                table: "MoneyMarketFunds");

            migrationBuilder.DropForeignKey(
                name: "FK_PortfolioCashFlows_Portfolios_PortfolioId",
                table: "PortfolioCashFlows");

            migrationBuilder.DropForeignKey(
                name: "FK_PortfolioTrades_Portfolios_PortfolioId",
                table: "PortfolioTrades");

            migrationBuilder.DropForeignKey(
                name: "FK_PortfolioValuations_Portfolios_PortfolioId",
                table: "PortfolioValuations");

            migrationBuilder.DropTable(
                name: "Portfolios");

            migrationBuilder.DropIndex(
                name: "IX_PortfolioValuations_PortfolioId_Date",
                table: "PortfolioValuations");

            migrationBuilder.DropIndex(
                name: "IX_PortfolioTrades_PortfolioId",
                table: "PortfolioTrades");

            migrationBuilder.DropIndex(
                name: "IX_PortfolioCashFlows_PortfolioId",
                table: "PortfolioCashFlows");

            migrationBuilder.DropIndex(
                name: "IX_MoneyMarketFunds_PortfolioId_SecId_BoardId",
                table: "MoneyMarketFunds");

            migrationBuilder.DropIndex(
                name: "IX_ClosedPositionSessions_PortfolioId",
                table: "ClosedPositionSessions");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "PortfolioValuations");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "PortfolioTrades");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "PortfolioCashFlows");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "MoneyMarketFunds");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "ClosedPositionSessions");

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioValuations_Date",
                table: "PortfolioValuations",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MoneyMarketFunds_SecId_BoardId",
                table: "MoneyMarketFunds",
                columns: new[] { "SecId", "BoardId" },
                unique: true);
        }
    }
}
