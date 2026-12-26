using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetClinic.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLineItemName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "LineItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // Items added before this migration get the name that the price list has now, which is what they showed.
            migrationBuilder.Sql(
                """
                UPDATE "LineItems" AS item SET "Name" = service."Name"
                FROM "Services" AS service WHERE item."ServiceId" = service."Id";

                UPDATE "LineItems" AS item SET "Name" = medication."Name"
                FROM "Medications" AS medication WHERE item."MedicationId" = medication."Id";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "LineItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Name",
                table: "LineItems");
        }
    }
}
