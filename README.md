## Honeyslop

Catch-all for HTTP requests that no real route answers. A small language model writes what the software a request probes
for would return (a camera's device info, a leaked `.env`, a WordPress installer), once per method, host and path; the
answer is cached in PostgreSQL and served to everyone who asks again, until an operator has it regenerated with a
comment for the model or writes it by hand. Entries can also be made by hand before anyone asks, and responses can be
held back by a delay set on a client, on an entry or as the default, to keep scanners waiting. With Auto-Delay on, each
client without a delay of its own is held, within a set range, just short of when it has been seen to give up, and its
answer is sent a little at a time until then. Every request is recorded, and any text can be made a honeytoken, such as
a password out of a generated `.env`: the requests that bring it back are linked to it, and so are the entries it is in.
With Auto-Honeytokens on, every new generation gets a random one of its own. The networks that scan can be sent an abuse
report with their request log attached; the reports that bounce show up next to the addresses that bounced them.

### Services

|                          |                                                                                                             |
| ------------------------ | ----------------------------------------------------------------------------------------------------------- |
| `src/Honeyslop.Trap`     | The catch-all: answers from the cache, queues what it has not seen and waits for it                         |
| `src/Honeyslop.Worker`   | The queues: generations, Auto-Delay learning, honeytokens in past requests, abuse reports and their bounces |
| `src/Honeyslop.Admin`    | Admin web app from `web/` (React, updated live over SignalR), MCP at `/mcp`                                 |
| `src/Honeyslop.Migrator` | Creates the database and applies migrations                                                                 |
| `llm/`, `model/`         | `llama-server` and the Qwen3-4B model images                                                                |

### Configuration

| Trap                           | Default        |                                                                               |
| ------------------------------ | -------------- | ----------------------------------------------------------------------------- |
| `DB_CONNECTION_STRING`         |                | PostgreSQL                                                                    |
| `TRAP_PORT`, `MANAGEMENT_PORT` | `8080`, `8081` | Catch-all; health and metrics                                                 |
| `TRUSTED_NETWORKS`             | `10.0.0.0/8`   | Proxies trusted with `X-Forwarded-For`                                        |
| `STATIC_EXTENSIONS`            | built in       | Extensions of static files, unless set in the admin                           |
| `STATIC_PATTERN`               |                | Regular expression for static files instead of the extensions                 |
| `MAX_TARGET_LENGTH`            | `1024`         | Longer paths get a 414 without the model, at most 2048                        |
| `RESPONSE_DELAY_MILLISECONDS`  | `0`            | Least time from a request to an answer from an entry, unless set in the admin |
| `NOISE_DIRECTORY`              | `noise`        | `noise1`–`noise3` served to noisy clients and entries; the image builds them  |

| Admin                                                                                     | Default                                               |                                                                              |
| ----------------------------------------------------------------------------------------- | ----------------------------------------------------- | ---------------------------------------------------------------------------- |
| `DB_CONNECTION_STRING`                                                                    |                                                       | PostgreSQL                                                                   |
| `PORT`                                                                                    | `8080`                                                |                                                                              |
| `LLM_URL`                                                                                 |                                                       | Model servers for the Generators page                                        |
| `OIDC_AUTHORITY`                                                                          |                                                       | Sign-in issuer; without it, an authenticating proxy goes in front            |
| `OIDC_CLIENT_ID`, `OIDC_CLIENT_SECRET`                                                    | `honeyslop`                                           |                                                                              |
| `MCP_RESOURCE`                                                                            |                                                       | Public URL of `/mcp`; turns MCP on when sign-in is on                        |
| `GEOIP_DATABASE`                                                                          | `/app/geoip/country.mmdb`                             | DB-IP country database                                                       |
| `USER_AGENT`                                                                              | `Honeyslop (+https://github.com/vorobalek/honeyslop)` | For RIPEstat lookups                                                         |
| `ABUSE_REPORT_SENDER_NAME`, `SMTP_FROM`                                                   |                                                       | Shown on a report before it is sent                                          |
| `MAINTENANCE_INTERVAL_SECONDS`                                                            | `60`                                                  | Expiration and pruning                                                       |
| `STATIC_EXTENSIONS`, `STATIC_PATTERN`, `MAX_TARGET_LENGTH`, `RESPONSE_DELAY_MILLISECONDS` | as for the trap                                       | Set like the trap's: they check hand-made entries and show the default delay |

| Worker                                        | Default          |                                                             |
| --------------------------------------------- | ---------------- | ----------------------------------------------------------- |
| `DB_CONNECTION_STRING`                        |                  | PostgreSQL                                                  |
| `LLM_URL`                                     |                  | Model servers: a headless service or comma-separated URLs   |
| `GENERATION_WORKERS`                          | `6`              | Concurrent generations per instance                         |
| `GENERATION_MAX_ATTEMPTS`                     | `3`              | Broken answers before a path gets a 404                     |
| `LLM_MAX_TOKENS`, `LLM_TEMPERATURE`           | `1024`, `0.7`    |                                                             |
| `LLM_TOP_P`, `LLM_TOP_K`, `LLM_MIN_P`         | `0.8`, `20`, `0` | Sampling, as Qwen recommends for the model                  |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_STARTTLS`     | `587`, `true`    |                                                             |
| `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM` |                  |                                                             |
| `MAX_ATTACHED_REQUESTS`                       | `50000`          | Requests in the attached archive                            |
| `IMAP_HOST`, `IMAP_PORT`                      | `993`            | Mailbox that receives the bounces; without it none are read |
| `IMAP_USERNAME`, `IMAP_PASSWORD`              |                  |                                                             |
| `IMAP_FOLDERS`                                | `INBOX`          | Comma-separated folders to read                             |
| `IMAP_POLL_SECONDS`                           | `300`            |                                                             |
| `MANAGEMENT_PORT`                             | `8081`           | Health and metrics                                          |

Cache lifetimes, generation limits, request retention, the public view, the default response delay, what counts as a
static file and how it is answered, Auto-Delay with its range, noise defence, Auto-Honeytokens with their length and the
abuse addresses that never get reports are edited in the admin or over MCP.

### Development

```bash
HONEYSLOP_COMMIT=$(git rev-parse HEAD) docker compose up -d --build
```

The admin is on `:8090` (sign in with any user name), the trap on `:8080`, Mailpit on `:8025`; `--profile llm` adds the
model server on `:18080`. `npm run dev` in `web` serves the app with hot reload against the admin at
`HONEYSLOP_ADMIN_URL`.

The header links to the commit the admin was built from, and the `?` next to it lists the replicas of every component
with theirs. Images take it as the `COMMIT` build argument. The trap, the worker and the admin report it to the database
every 15 seconds under `POD_NAME` (the host name by default), the migrator when it finishes, and the `llm/` image as a
model tag.

### Tests

```bash
dotnet test Honeyslop.sln
(cd web && npm run check)
```

`Honeyslop.Data.Tests` need Docker. `tests/visual/reset.sh` seeds `honeyslop_visual` for the browser checks:
`capture.mjs` and `compare.mjs` in `tests/visual` diff screenshots of every admin page, and `npm run audit:renders` in
`web`, after `npm run build:audit` and a Release build of the admin, holds every admin action to a render budget, on a
database it seeds anew every time. The `render-audit` workflow runs the latter on every PR and before the images are
published.

### Formatting

```shell
dotnet tool restore && dotnet csharpier format .
npm --prefix web run prettify
```

CSharpier formats C# and project files, Prettier everything else. The PR checks fail on what is not formatted. Building
the backend or the web app turns on a hook that formats every commit.

Countries come from [DB-IP](https://db-ip.com) IP to Country Lite, licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
