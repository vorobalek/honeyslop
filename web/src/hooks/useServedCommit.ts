import { getSession, subscribeSession } from '../lib/hubConnection';
import { useSyncExternalStore } from 'react';

const LOADED = import.meta.env.HONEYSLOP_COMMIT || null;

// The admin tells its commit on every connection, so a release shows up when the page reconnects after it.
const servedCommit = () => getSession()?.webCommit ?? LOADED;

export function useServedCommit(): { commit: string | null; outdated: boolean } {
    const commit = useSyncExternalStore(subscribeSession, servedCommit);
    return { commit, outdated: LOADED !== null && commit !== LOADED };
}
