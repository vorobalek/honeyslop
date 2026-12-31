import { useWatch } from '../../hooks/useWatch';
import { useWatchPresence } from '../../hooks/useWatched';
import { QueryValues } from '../../lib/listQuery';
import { deleteRequests } from '../../lib/requests';
import { createSelectionStore } from '../../lib/selectionStore';
import { RequestColumnType } from '../../types/requestColumnType';
import { RequestFilterType } from '../../types/requestFilterType';
import { RequestsViewType } from '../../types/requestsViewType';
import { SortingType } from '../../types/sortingType';
import DeleteSelectedButton from '../Common/DeleteSelectedButton';
import ListPager from '../Common/ListPager';
import Presence from '../Common/Presence';
import RequestsCount from './RequestsCount';
import RequestsTable from './RequestsTable';
import React, { useEffect, useMemo } from 'react';

type RequestsPanelProps = {
    path: string;
    filter: RequestFilterType;
    links: QueryValues;
    sorting: SortingType<RequestColumnType> | null;
    page: number;
};

const selectRequests = (view: RequestsViewType) => view.requests;

const RequestsPanel: React.FC<RequestsPanelProps> = ({ path, filter, links, sorting, page }) => {
    const watch = useWatch({ view: 'requests', query: { filter, sort: sorting, page } });
    const presence = useWatchPresence(watch);
    const selection = useMemo(() => createSelectionStore(), []);
    useEffect(() => selection.replace([]), [watch, selection]);
    if (presence !== 'present') return <Presence presence={presence} />;
    return (
        <div>
            <div className='actions'>
                <DeleteSelectedButton
                    selection={selection}
                    kind='requests'
                    remove={deleteRequests}
                />
                <RequestsCount watch={watch} />
            </div>
            <RequestsTable
                watch={watch}
                selection={selection}
                marked={filter.honeytokenId === null}
                path={path}
                links={links}
                sorting={sorting}
            />
            <ListPager
                watch={watch}
                select={selectRequests}
                path={path}
                filter={links}
                sorting={sorting}
                newer='← Newer'
            />
        </div>
    );
};

export default React.memo(RequestsPanel);
