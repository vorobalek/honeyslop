using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_honeytokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "noise",
                schema: "public",
                table: "request",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "response_started",
                schema: "public",
                table: "request",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "honeytoken",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    value = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    value_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    fields = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    search_below_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_honeytoken", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "request_honeytoken",
                schema: "public",
                columns: table => new
                {
                    request_id = table.Column<long>(type: "bigint", nullable: false),
                    honeytoken_id = table.Column<long>(type: "bigint", nullable: false),
                    found = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_request_honeytoken", x => new { x.request_id, x.honeytoken_id });
                    table.ForeignKey(
                        name: "fk_request_honeytoken_honeytoken_honeytoken_id",
                        column: x => x.honeytoken_id,
                        principalSchema: "public",
                        principalTable: "honeytoken",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_request_honeytoken_request_request_id",
                        column: x => x.request_id,
                        principalSchema: "public",
                        principalTable: "request",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_honeytoken_value_hash",
                schema: "public",
                table: "honeytoken",
                column: "value_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_request_honeytoken_honeytoken_id_request_id",
                schema: "public",
                table: "request_honeytoken",
                columns: new[] { "honeytoken_id", "request_id" });

            migrationBuilder.Sql(
                """
                create function public.notify_honeytoken_change() returns trigger language plpgsql as $$
                begin
                    perform pg_notify('honeyslop_honeytokens', '');
                    return null;
                end
                $$;

                create trigger honeytoken_changed
                    after insert or update or delete on public.honeytoken
                    for each statement execute function public.notify_honeytoken_change();

                create trigger request_honeytoken_found
                    after insert on public.request_honeytoken
                    for each statement execute function public.notify_honeytoken_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "request_honeytoken",
                schema: "public");

            migrationBuilder.DropTable(
                name: "honeytoken",
                schema: "public");

            migrationBuilder.Sql("drop function if exists public.notify_honeytoken_change();");

            migrationBuilder.DropColumn(
                name: "noise",
                schema: "public",
                table: "request");

            migrationBuilder.DropColumn(
                name: "response_started",
                schema: "public",
                table: "request");
        }
    }
}
