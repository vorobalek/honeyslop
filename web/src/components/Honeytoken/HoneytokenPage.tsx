import { useQuery } from '../../hooks/useLocation';
import { useWatch } from '../../hooks/useWatch';
import { useWatchPresence } from '../../hooks/useWatched';
import { REQUEST_COLUMNS } from '../../lib/constants';
import { choiceParam, METHOD_CHOICE, OUTCOME_CHOICE } from '../../lib/filterChoices';
import { listPath, pageParam, sortingParam, textParam } from '../../lib/listQuery';
import Link from '../Common/Link';
import PageNotice from '../Common/PageNotice';
import Presence from '../Common/Presence';
import EntriesPanel from '../Entries/EntriesPanel';
import RequestFilters from '../Filters/RequestFilters';
import RequestsPanel from '../Requests/RequestsPanel';
import HoneytokenDetails from './HoneytokenDetails';
import React, { useMemo } from 'react';

type HoneytokenPageProps = {
    id: number;
};

const HoneytokenPage: React.FC<HoneytokenPageProps> = ({ id }) => {
    const query = useQuery();
    const { clientIp, method, host, target, outcome, sorting, page } = useMemo(
        () => ({
            clientIp: textParam(query, 'ClientIp'),
            method: choiceParam(query, METHOD_CHOICE),
            host: textParam(query, 'Host'),
            target: textParam(query, 'Target'),
            outcome: choiceParam(query, OUTCOME_CHOICE),
            sorting: sortingParam(query, REQUEST_COLUMNS),
            page: pageParam(query),
        }),
        [query],
    );
    const pagePath = `/tokens/${id}`;
    const path = listPath(pagePath, query, '');
    const filter = useMemo(
        () => ({
            clientIp: clientIp || null,
            method: method || null,
            host: host || null,
            target: target || null,
            outcome: outcome || null,
            entryId: null,
            honeytokenId: id,
        }),
        [id, clientIp, method, host, target, outcome],
    );
    const links = useMemo(
        () => ({ ClientIp: clientIp, Method: method, Host: host, Target: target, Outcome: outcome }),
        [clientIp, method, host, target, outcome],
    );
    const watch = useWatch({ view: 'honeytoken', id });
    const presence = useWatchPresence(watch);

    if (presence !== 'present') return <Presence presence={presence} />;
    return (
        <>
            <p className='back'>
                <Link to='/tokens'>← All honeytokens</Link>
            </p>
            <PageNotice />
            <HoneytokenDetails watch={watch} />
            <h2>Requests with it</h2>
            <RequestFilters
                path={path}
                clientIp={clientIp}
                clientIpLocked={false}
                method={method}
                host={host}
                target={target}
                outcome={outcome}
                entryId={null}
            />
            <RequestsPanel
                path={path}
                filter={filter}
                links={links}
                sorting={sorting}
                page={page}
            />
            <h2>Entries with it</h2>
            <EntriesPanel
                path={pagePath}
                prefix='Entries.'
                honeytokenId={id}
            />
        </>
    );
};

export default React.memo(HoneytokenPage);
