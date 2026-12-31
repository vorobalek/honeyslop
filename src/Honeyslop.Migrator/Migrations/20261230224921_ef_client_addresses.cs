using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Honeyslop.Migrator.Migrations
{
    /// <inheritdoc />
    public partial class ef_client_addresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A dual-stack socket names IPv4 clients ::ffff:192.0.2.1, and from now on they are stored as 192.0.2.1.
            // One client may have a report waiting under each name, and only one may wait: the one being sent, or else the older.
            migrationBuilder.Sql("""
                UPDATE public.abuse_report
                SET status = 2, error = 'Another report about this address was waiting already.', updated_at = now()
                WHERE id IN (
                    SELECT id
                    FROM (
                        SELECT id, row_number() OVER (PARTITION BY regexp_replace(client_ip, '^::ffff:(?=.*[.])', '') ORDER BY claimed_at DESC NULLS LAST, id) AS place
                        FROM public.abuse_report
                        WHERE status = 0) AS waiting
                    WHERE place > 1);
                UPDATE public.abuse_report SET client_ip = substr(client_ip, 8) WHERE client_ip LIKE '::ffff:%.%.%.%';
                DELETE FROM public.client_whois WHERE client_ip LIKE '::ffff:%.%.%.%';
                """);
            // The big ones go in batches committed one by one, so that a running trap never waits long. Safe to run again.
            foreach (var table in new[] { "request", "entry" })
                migrationBuilder.Sql(
                    $"""
                     DO $$
                     DECLARE
                         first bigint;
                         last bigint;
                     BEGIN
                         SELECT min(id), max(id) INTO first, last FROM public.{table};
                         WHILE first <= last LOOP
                             UPDATE public.{table} SET client_ip = substr(client_ip, 8)
                             WHERE id >= first AND id < first + 5000 AND client_ip LIKE '::ffff:%.%.%.%';
                             COMMIT;
                             first := first + 5000;
                         END LOOP;
                     END $$;
                     """,
                    suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
