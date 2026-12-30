import { useWatch } from '../../hooks/useWatch';
import { useWatched, useWatchPresence } from '../../hooks/useWatched';
import { entryStateBadge } from '../../lib/badges';
import { requestLine } from '../../lib/entries';
import { EntryViewType } from '../../types/entryViewType';
import Link from '../Common/Link';
import React from 'react';

type StaticEntryProps = {
    id: number;
};

const selectState = (view: EntryViewType | undefined) => view?.state;
const selectRequest = (view: EntryViewType | undefined) => view && requestLine(view.entry);
const selectCurrentId = (view: EntryViewType | undefined) => view?.currentId ?? null;

const StaticEntry: React.FC<StaticEntryProps> = ({ id }) => {
    const watch = useWatch({ view: 'entry', id });
    const presence = useWatchPresence(watch);
    const state = useWatched(watch, selectState);
    const request = useWatched(watch, selectRequest);
    const currentId = useWatched(watch, selectCurrentId);

    if (presence !== 'present' || state === undefined) return `Entry ${id} no longer exists`;
    return (
        <>
            <span className={entryStateBadge(state)}>{state.toLowerCase()}</span>{' '}
            <Link
                className='mono'
                to={`/entries/${id}`}
            >
                {request}
            </Link>
            {currentId !== null && (
                <>
                    {', now answered by '}
                    <Link to={`/entries/${currentId}`}>{`entry ${currentId}`}</Link>
                </>
            )}
        </>
    );
};

export default React.memo(StaticEntry);
