using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_entry_honeytokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "search_entries_below_id",
                schema: "public",
                table: "honeytoken",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "entry_honeytoken",
                schema: "public",
                columns: table => new
                {
                    entry_id = table.Column<long>(type: "bigint", nullable: false),
                    honeytoken_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entry_honeytoken", x => new { x.entry_id, x.honeytoken_id });
                    table.ForeignKey(
                        name: "fk_entry_honeytoken_entry_entry_id",
                        column: x => x.entry_id,
                        principalSchema: "public",
                        principalTable: "entry",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_entry_honeytoken_honeytoken_honeytoken_id",
                        column: x => x.honeytoken_id,
                        principalSchema: "public",
                        principalTable: "honeytoken",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_entry_honeytoken_honeytoken_id",
                schema: "public",
                table: "entry_honeytoken",
                column: "honeytoken_id");

            // The entries are still to be searched for the honeytokens there are.
            migrationBuilder.Sql(
                """
                update public.honeytoken set search_entries_below_id = 9223372036854775807;

                create trigger entry_honeytoken_found
                    after insert on public.entry_honeytoken
                    for each statement execute function public.notify_honeytoken_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entry_honeytoken",
                schema: "public");

            migrationBuilder.DropColumn(
                name: "search_entries_below_id",
                schema: "public",
                table: "honeytoken");
        }
    }
}
