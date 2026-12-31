using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_request_deleted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The pages open in the admin follow the log, and until now they were not told of what left it.
            migrationBuilder.Sql("""
                create trigger request_deleted
                    after delete on public.request
                    for each statement execute function public.notify_request_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("drop trigger request_deleted on public.request;");
        }
    }
}
