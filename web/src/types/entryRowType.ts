import { EntryStateType } from './entryStateType';

export interface EntryRowType {
    id: number;
    state: EntryStateType;
    forStatic: boolean;
    method: string | null;
    host: string | null;
    target: string | null;
    responseStatus: number | null;
    bodyLength: number;
    hits: number;
    attempts: number;
    generator: string | null;
    error: string | null;
    createdAt: string;
    claimedAt: string | null;
    requestedAt: string | null;
    lastHitAt: string | null;
}
