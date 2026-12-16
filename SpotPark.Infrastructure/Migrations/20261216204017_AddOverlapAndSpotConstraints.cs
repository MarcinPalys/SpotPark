using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SpotPark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOverlapAndSpotConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "ParkingSpots",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ParkingSpots",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "ParkingSpots",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservation_Range",
                table: "Reservations",
                sql: "\"EndDate\" > \"StartDate\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParkingSpot_Coordinates",
                table: "ParkingSpots",
                sql: "\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParkingSpot_Price",
                table: "ParkingSpots",
                sql: "\"PricePerHour\" > 0 AND \"PricePerHour\" <= 1000");

            // The database itself refuses overlapping bookings/windows for the same spot, even when two
            // requests pass the application check at the same moment. Ranges are half-open [start, end),
            // so back-to-back bookings are allowed. Cancelled reservations (Status = 2) do not block.
            migrationBuilder.Sql("""
                ALTER TABLE "Reservations"
                ADD CONSTRAINT "EX_Reservations_NoOverlap"
                EXCLUDE USING gist (
                    "ParkingSpotId" WITH =,
                    tstzrange("StartDate", "EndDate", '[)') WITH &&
                ) WHERE ("Status" <> 2);
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "ParkingSpotAvailabilities"
                ADD CONSTRAINT "EX_ParkingSpotAvailabilities_NoOverlap"
                EXCLUDE USING gist (
                    "ParkingSpotId" WITH =,
                    tstzrange("StartDate", "EndDate", '[)') WITH &&
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Reservations" DROP CONSTRAINT "EX_Reservations_NoOverlap";""");
            migrationBuilder.Sql("""ALTER TABLE "ParkingSpotAvailabilities" DROP CONSTRAINT "EX_ParkingSpotAvailabilities_NoOverlap";""");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservation_Range",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ParkingSpot_Coordinates",
                table: "ParkingSpots");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ParkingSpot_Price",
                table: "ParkingSpots");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "ParkingSpots",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ParkingSpots",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "ParkingSpots",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);
        }
    }
}
