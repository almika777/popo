using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Popo.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AllowIncompleteClosedSessionAmounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "SoldCleanAmount",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: true,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8);

            migrationBuilder.AlterColumn<double>(
                name: "Commission",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: true,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8);

            migrationBuilder.AlterColumn<double>(
                name: "BoughtCleanAmount",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: true,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "SoldCleanAmount",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8,
                oldNullable: true);

            migrationBuilder.AlterColumn<double>(
                name: "Commission",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8,
                oldNullable: true);

            migrationBuilder.AlterColumn<double>(
                name: "BoughtCleanAmount",
                table: "ClosedPositionSessions",
                type: "double precision",
                precision: 28,
                scale: 8,
                nullable: false,
                defaultValue: 0.0,
                oldClrType: typeof(double),
                oldType: "double precision",
                oldPrecision: 28,
                oldScale: 8,
                oldNullable: true);
        }
    }
}
