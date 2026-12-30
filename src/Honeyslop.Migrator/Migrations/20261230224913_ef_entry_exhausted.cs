using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_entry_exhausted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "exhausted",
                schema: "public",
                table: "entry",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Three was the limit unless configured otherwise.
            migrationBuilder.Sql("UPDATE public.entry SET exhausted = true WHERE status = 2 AND attempts >= 3;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "exhausted",
                schema: "public",
                table: "entry");
        }
    }
}
