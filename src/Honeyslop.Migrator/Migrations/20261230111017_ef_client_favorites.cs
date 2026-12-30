using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_client_favorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "client_favorite",
                schema: "public",
                columns: table => new
                {
                    client_ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    added_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_client_favorite", x => x.client_ip);
                });

            migrationBuilder.Sql(
                """
                create function public.notify_client_favorite_change() returns trigger language plpgsql as $$
                begin
                    perform pg_notify('honeyslop_favorites', '');
                    return null;
                end
                $$;

                create trigger client_favorite_changed
                    after insert or update or delete on public.client_favorite
                    for each statement execute function public.notify_client_favorite_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                drop trigger if exists client_favorite_changed on public.client_favorite;
                drop function if exists public.notify_client_favorite_change();
                """);

            migrationBuilder.DropTable(
                name: "client_favorite",
                schema: "public");
        }
    }
}
