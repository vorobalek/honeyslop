import { useQuery } from '../../hooks/useLocation';
import { useTitle } from '../../hooks/useTitle';
import { REQUEST_COLUMNS } from '../../lib/constants';
import { choiceParam, METHOD_CHOICE, OUTCOME_CHOICE } from '../../lib/filterChoices';
import { numberParam, pageParam, sortingParam, textParam } from '../../lib/listQuery';
import Link from '../Common/Link';
import PageNotice from '../Common/PageNotice';
import RequestFilters from '../Filters/RequestFilters';
import RequestsPanel from './RequestsPanel';
import React, { useMemo } from 'react';

const RequestsPage: React.FC = () => {
    useTitle('Requests');
    const query = useQuery();
    const params = useMemo(
        () => ({
            clientIp: textParam(query, 'ClientIp'),
            method: choiceParam(query, METHOD_CHOICE),
            host: textParam(query, 'Host'),
            target: textParam(query, 'Target'),
            outcome: choiceParam(query, OUTCOME_CHOICE),
            entryId: numberParam(query, 'EntryId'),
            sorting: sortingParam(query, REQUEST_COLUMNS),
            page: pageParam(query),
        }),
        [query],
    );
    const { clientIp, method, host, target, outcome, entryId, sorting, page } = params;
    const filter = useMemo(
        () => ({
            clientIp: clientIp || null,
            method: method || null,
            host: host || null,
            target: target || null,
            outcome: outcome || null,
            entryId,
            honeytokenId: null,
        }),
        [clientIp, method, host, target, outcome, entryId],
    );
    const links = useMemo(
        () => ({ ClientIp: clientIp, Method: method, Host: host, Target: target, Outcome: outcome, EntryId: entryId }),
        [clientIp, method, host, target, outcome, entryId],
    );
    return (
        <>
            <PageNotice />
            <RequestFilters
                path='/requests'
                clientIp={clientIp}
                clientIpLocked={false}
                method={method}
                host={host}
                target={target}
                outcome={outcome}
                entryId={entryId}
            />
            {entryId !== null && (
                <p className='notice'>
                    {'Only requests answered with '}
                    <Link to={`/entries/${entryId}`}>{`entry ${entryId}`}</Link>.
                </p>
            )}
            <RequestsPanel
                path='/requests'
                filter={filter}
                links={links}
                sorting={sorting}
                page={page}
            />
        </>
    );
};

export default React.memo(RequestsPage);
