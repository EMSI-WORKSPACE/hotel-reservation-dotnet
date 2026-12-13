using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hotel.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationDiscountFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MontantAvantRemise",
                table: "Reservations",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MontantRemise",
                table: "Reservations",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "TypeRemise",
                table: "Reservations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ValeurRemise",
                table: "Reservations",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MontantAvantRemise",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "MontantRemise",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "TypeRemise",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ValeurRemise",
                table: "Reservations");
        }
    }
}
