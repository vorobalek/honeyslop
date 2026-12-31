import { useQuery } from '../../hooks/useLocation';
import { useTitle } from '../../hooks/useTitle';
import { useWatch } from '../../hooks/useWatch';
import { useWatchPresence } from '../../hooks/useWatched';
import { HONEYTOKEN_COLUMNS } from '../../lib/constants';
import { deleteHoneytokens } from '../../lib/honeytokens';
import { pageParam, sortingParam, textParam } from '../../lib/listQuery';
import { createSelectionStore } from '../../lib/selectionStore';
import { HoneytokensViewType } from '../../types/honeytokensViewType';
import DeleteSelectedButton from '../Common/DeleteSelectedButton';
import ListPager from '../Common/ListPager';
import PageNotice from '../Common/PageNotice';
import Presence from '../Common/Presence';
import HoneytokensCount from './HoneytokensCount';
import HoneytokensFilter from './HoneytokensFilter';
import HoneytokensTable from './HoneytokensTable';
import NewHoneytokenButton from './NewHoneytokenButton';
import React, { useEffect, useMemo } from 'react';

const selectHoneytokens = (view: HoneytokensViewType) => view.honeytokens;

const HoneytokensPage: React.FC = () => {
    useTitle('Honeytokens');
    const query = useQuery();
    const search = textParam(query, 'Search');
    const sorting = useMemo(() => sortingParam(query, HONEYTOKEN_COLUMNS), [query]);
    const links = useMemo(() => ({ Search: search }), [search]);
    const watch = useWatch({
        view: 'honeytokens',
        query: { search: search || null, sort: sorting, page: pageParam(query) },
    });
    const presence = useWatchPresence(watch);
    const selection = useMemo(() => createSelectionStore(), []);
    useEffect(() => selection.replace([]), [watch, selection]);
    if (presence !== 'present') return <Presence presence={presence} />;
    return (
        <>
            <PageNotice />
            <HoneytokensFilter search={search} />
            <div className='actions'>
                <NewHoneytokenButton />
                <DeleteSelectedButton
                    selection={selection}
                    kind='honeytokens'
                    remove={deleteHoneytokens}
                />
                <HoneytokensCount watch={watch} />
            </div>
            <HoneytokensTable
                watch={watch}
                selection={selection}
                links={links}
                sorting={sorting}
            />
            <ListPager
                watch={watch}
                select={selectHoneytokens}
                path='/tokens'
                filter={links}
                sorting={sorting}
                newer='← Newer'
            />
        </>
    );
};

export default React.memo(HoneytokensPage);
