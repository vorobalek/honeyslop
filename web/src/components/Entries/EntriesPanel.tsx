import { useQuery } from '../../hooks/useLocation';
import { useSession } from '../../hooks/useSession';
import { useWatch } from '../../hooks/useWatch';
import { useWatchPresence } from '../../hooks/useWatched';
import { ENTRY_COLUMNS } from '../../lib/constants';
import { choiceParam, ORIGIN_CHOICE, STATE_CHOICE } from '../../lib/filterChoices';
import { listPath, ownQuery, pageParam, sortingParam, textParam } from '../../lib/listQuery';
import { createSelectionStore } from '../../lib/selectionStore';
import { EntriesViewType } from '../../types/entriesViewType';
import ListPager from '../Common/ListPager';
import Presence from '../Common/Presence';
import EntryFilters from '../Filters/EntryFilters';
import EntriesActions from './EntriesActions';
import EntriesStats from './EntriesStats';
import EntriesTable from './EntriesTable';
import React, { useEffect, useMemo } from 'react';

const selectEntries = (view: EntriesViewType) => view.entries;

type EntriesPanelProps = {
    path: string;
    prefix?: string;
    honeytokenId: number | null;
};

const EntriesPanel: React.FC<EntriesPanelProps> = ({ path: pagePath, prefix = '', honeytokenId }) => {
    const { canOperate } = useSession();
    const query = useQuery();
    const path = listPath(pagePath, query, prefix);
    const { host, target, state, origin, sorting, page } = useMemo(() => {
        const own = ownQuery(query, prefix);
        return {
            host: textParam(own, 'Host'),
            target: textParam(own, 'Target'),
            state: choiceParam(own, STATE_CHOICE),
            origin: canOperate ? choiceParam(own, ORIGIN_CHOICE) : '',
            sorting: sortingParam(own, ENTRY_COLUMNS),
            page: pageParam(own),
        };
    }, [query, prefix, canOperate]);
    const filter = useMemo(
        () => ({
            host: host || null,
            target: target || null,
            state: state || null,
            origin: origin || null,
            honeytokenId,
        }),
        [host, target, state, origin, honeytokenId],
    );
    const links = useMemo(
        () => ({ Host: host, Target: target, State: state, Origin: origin }),
        [host, target, state, origin],
    );
    const watch = useWatch({ view: 'entries', query: { filter, sort: sorting, page } });
    const presence = useWatchPresence(watch);
    const selection = useMemo(() => createSelectionStore(), []);
    useEffect(() => selection.replace([]), [watch, selection]);

    if (presence !== 'present') return <Presence presence={presence} />;
    return (
        <>
            <EntryFilters
                path={path}
                prefix={prefix}
                host={host}
                target={target}
                state={state}
                origin={origin}
            />
            <div>
                {honeytokenId === null && <EntriesStats watch={watch} />}
                <EntriesActions
                    watch={watch}
                    selection={selection}
                    filter={filter}
                    prefix={prefix}
                />
                <EntriesTable
                    watch={watch}
                    selection={selection}
                    path={path}
                    prefix={prefix}
                    links={links}
                    sorting={sorting}
                />
                <ListPager
                    watch={watch}
                    select={selectEntries}
                    path={path}
                    prefix={prefix}
                    filter={links}
                    sorting={sorting}
                    newer='← Newer'
                />
            </div>
        </>
    );
};

export default React.memo(EntriesPanel);
