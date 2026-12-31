#!/usr/bin/env bash
# The admin the render audit runs against, on a database of its own that is seeded anew: no run sees what another left.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
export VISUAL_DATABASE=honeyslop_audit
"$ROOT/tests/visual/reset.sh"
export DB_CONNECTION_STRING="Server=localhost;Port=5432;Database=$VISUAL_DATABASE;User Id=honeyslop;Password=honeyslop"
export OIDC_AUTHORITY=http://localhost:8099/honeyslop OIDC_CLIENT_SECRET=honeyslop
export LLM_URL=http://localhost:18080 SMTP_HOST=localhost SMTP_FROM=abuse-reports@honeyslop.localhost
exec dotnet run --no-build --no-launch-profile --configuration Release --project "$ROOT/src/Honeyslop.Admin" \
    > "$ROOT/web/audit-admin.log" 2>&1
