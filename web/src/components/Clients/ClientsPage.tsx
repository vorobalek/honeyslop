import { useQuery } from '../../hooks/useLocation';
import { useTitle } from '../../hooks/useTitle';
import { useWatch } from '../../hooks/useWatch';
import { useWatchPresence } from '../../hooks/useWatched';
import { CLIENT_COLUMNS } from '../../lib/constants';
import { numberParam, pageParam, sortingParam, textParam } from '../../lib/listQuery';
import { ClientsViewType } from '../../types/clientsViewType';
import ListPager from '../Common/ListPager';
import Presence from '../Common/Presence';
import ClientFilters from '../Filters/ClientFilters';
import ClientsCount from './ClientsCount';
import ClientsTable from './ClientsTable';
import React, { useMemo } from 'react';

const selectClients = (view: ClientsViewType) => view.clients;

const ClientsPage: React.FC = () => {
    useTitle('Clients');
    const query = useQuery();
    const days = numberParam(query, 'Days') ?? 7;
    const favoritesOnly = textParam(query, 'Favorites') !== '';
    const sorting = useMemo(() => sortingParam(query, CLIENT_COLUMNS), [query]);
    const links = useMemo(() => ({ Days: days, Favorites: favoritesOnly ? 1 : null }), [days, favoritesOnly]);
    const watch = useWatch({ view: 'clients', query: { days, sort: sorting, page: pageParam(query), favoritesOnly } });
    const presence = useWatchPresence(watch);
    if (presence !== 'present') return <Presence presence={presence} />;
    return (
        <>
            <ClientFilters
                days={days}
                favoritesOnly={favoritesOnly}
            />
            <div className='actions'>
                <ClientsCount watch={watch} />
            </div>
            <ClientsTable
                watch={watch}
                links={links}
                sorting={sorting}
                favoritesOnly={favoritesOnly}
            />
            <ListPager
                watch={watch}
                select={selectClients}
                path='/clients'
                filter={links}
                sorting={sorting}
                newer='← More recent'
            />
        </>
    );
};

export default React.memo(ClientsPage);
