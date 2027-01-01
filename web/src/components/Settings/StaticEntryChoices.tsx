import { useWatch } from '../../hooks/useWatch';
import { useWatched, useWatchPresence } from '../../hooks/useWatched';
import { pathOrId } from '../../lib/entries';
import { size } from '../../lib/numbers';
import { EntriesViewType } from '../../types/entriesViewType';
import ForStaticBadge from '../Common/ForStaticBadge';
import React, { useState } from 'react';

type StaticEntryChoicesProps = {
    host: string;
    target: string;
    onChoose: (id: number) => void;
};

const selectEntries = (view: EntriesViewType | undefined) => view?.entries;

const StaticEntryChoices: React.FC<StaticEntryChoicesProps> = ({ host, target, onChoose }) => {
    const [page, setPage] = useState(0);
    const watch = useWatch({
        view: 'entries',
        query: {
            filter: { host: host || null, target: target || null, state: 'Ready', origin: null, honeytokenId: null },
            sort: null,
            page,
        },
    });
    const presence = useWatchPresence(watch);
    const entries = useWatched(watch, selectEntries);

    if (presence !== 'present' || entries === undefined) return <p className='error'>Could not load the entries.</p>;
    if (entries.total === 0) return <p className='hint'>No ready entry matches.</p>;
    return (
        <>
            <div className='table-scroll choices'>
                <table>
                    <thead>
                        <tr>
                            <th />
                            <th>Method</th>
                            <th>Host</th>
                            <th>Path</th>
                            <th className='number'>Status</th>
                            <th className='number'>Size</th>
                        </tr>
                    </thead>
                    <tbody>
                        {entries.items.map((entry) => (
                            <tr key={entry.id}>
                                <td>
                                    <button
                                        type='button'
                                        onClick={() => onChoose(entry.id)}
                                    >
                                        Choose
                                    </button>
                                </td>
                                <td className='mono'>{entry.method}</td>
                                <td className='mono host'>{entry.host}</td>
                                <td className='mono target'>
                                    {pathOrId(entry)} {entry.forStatic && <ForStaticBadge />}
                                </td>
                                <td className='number mono'>{entry.responseStatus}</td>
                                <td className='number'>{size(entry.bodyLength)}</td>
                            </tr>
                        ))}
                    </tbody>
                </table>
            </div>
            {entries.pageCount > 1 && (
                <div className='actions pages'>
                    <span className='count'>{`Page ${page + 1} of ${entries.pageCount}`}</span>
                    <button
                        type='button'
                        disabled={page === 0}
                        onClick={() => setPage(page - 1)}
                    >
                        ← Newer
                    </button>
                    <button
                        type='button'
                        disabled={page + 1 >= entries.pageCount}
                        onClick={() => setPage(page + 1)}
                    >
                        Older →
                    </button>
                </div>
            )}
        </>
    );
};

export default React.memo(StaticEntryChoices);
