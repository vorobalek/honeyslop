import { ClientColumnType } from '../types/clientColumnType';
import { EntryColumnType } from '../types/entryColumnType';
import { EntryOriginType } from '../types/entryOriginType';
import { EntryStateType } from '../types/entryStateType';
import { HoneytokenColumnType } from '../types/honeytokenColumnType';
import { ReportColumnType } from '../types/reportColumnType';
import { RequestColumnType } from '../types/requestColumnType';
import { RequestOutcomeType } from '../types/requestOutcomeType';

export const ENTRY_STATES: readonly EntryStateType[] = ['Queued', 'Generating', 'Ready', 'Failed', 'Expired'];

export const ENTRY_ORIGINS: readonly EntryOriginType[] = ['Written', 'Guided', 'Generated', 'Fixed', 'Unknown'];

export const ENTRY_ORIGIN_LABELS: Record<EntryOriginType, string> = {
    Written: 'by hand',
    Guided: 'by the model with a comment',
    Generated: 'by the model',
    Fixed: 'by a fixed rule',
    Unknown: 'not recorded',
};

// Those of HTTP, then those of WebDAV.
export const LOGGED_METHODS: readonly string[] = [
    'GET',
    'HEAD',
    'POST',
    'PUT',
    'PATCH',
    'DELETE',
    'OPTIONS',
    'CONNECT',
    'TRACE',
    'PROPFIND',
    'PROPPATCH',
    'MKCOL',
    'COPY',
    'MOVE',
    'LOCK',
    'UNLOCK',
];

export const REQUEST_OUTCOMES: readonly RequestOutcomeType[] = [
    'Hit',
    'Generated',
    'Fallback',
    'Static',
    'Abandoned',
    'Error',
    'Waiting',
    'Noise',
];

export const ENTRY_COLUMNS: readonly EntryColumnType[] = [
    'Status',
    'Method',
    'Host',
    'Path',
    'Code',
    'Size',
    'Hits',
    'Created',
    'LastHit',
];

export const HONEYTOKEN_COLUMNS: readonly HoneytokenColumnType[] = ['Value', 'Requests', 'LastSeen', 'Created', 'By'];

export const REQUEST_COLUMNS: readonly RequestColumnType[] = [
    'Time',
    'Client',
    'Method',
    'Host',
    'Path',
    'Outcome',
    'Code',
    'Duration',
    'UserAgent',
];

export const CLIENT_COLUMNS: readonly ClientColumnType[] = [
    'Client',
    'Requests',
    'Hosts',
    'Paths',
    'FirstSeen',
    'LastSeen',
    'UserAgent',
];

export const REPORT_COLUMNS: readonly ReportColumnType[] = [
    'Requested',
    'Client',
    'By',
    'To',
    'Status',
    'Sent',
    'Requests',
    'Attempts',
    'Error',
];

export const HONEYTOKEN_MIN_LENGTH = 4;
export const HONEYTOKEN_MAX_LENGTH = 4096;
export const AUTO_HONEYTOKEN_MAX_LENGTH = 64;
export const SENDER_NAME_MAX_LENGTH = 128;
export const USER_AGENT_MAX_LENGTH = 512;
export const GUIDANCE_MAX_LENGTH = 2048;
export const RESPONSE_DELAY_MAX_MILLISECONDS = 600_000;
export const REQUEST_METHODS: readonly string[] = ['GET', 'HEAD', 'POST', 'PUT', 'PATCH', 'DELETE'];
export const RESPONSE_BODY_MAX_LENGTH = 65536;
export const STATIC_EXTENSIONS_MAX_LENGTH = 1024;
export const STATIC_PATTERN_MAX_LENGTH = 1024;
export const FILTER_DELAY = 400;
