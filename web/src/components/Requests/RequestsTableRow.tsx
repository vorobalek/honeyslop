import { outcomeBadge } from '../../lib/badges';
import { display } from '../../lib/time';
import { CountryType } from '../../types/countryType';
import { RequestRowType } from '../../types/requestRowType';
import ClientIp from '../Common/ClientIp';
import Link from '../Common/Link';
import HoneytokenSign from '../Honeytoken/HoneytokenSign';
import React from 'react';

type RequestsTableRowProps = {
    request: RequestRowType;
    country: CountryType | undefined;
    delay: number | undefined;
    learned: boolean;
    favorite: boolean;
    marked: boolean;
};

const RequestsTableRow: React.FC<RequestsTableRowProps> = ({ request, country, delay, learned, favorite, marked }) => (
    <tr>
        <td className='time'>
            <Link to={`/requests/${request.id}`}>{display(request.receivedAt)}</Link>
            {marked && request.honeytokens.length > 0 && <HoneytokenSign honeytokens={request.honeytokens} />}
        </td>
        <td className='mono'>
            <ClientIp
                ip={request.clientIp}
                country={country}
                delay={delay}
                learned={learned}
                favorite={favorite}
            />
        </td>
        <td className='mono'>{request.method}</td>
        <td className='mono host'>{request.host}</td>
        <td className='mono target'>
            {request.entryId !== null ? (
                <Link to={`/entries/${request.entryId}`}>{request.target}</Link>
            ) : (
                request.target
            )}
        </td>
        <td>
            <span className={outcomeBadge(request.outcome)}>{request.outcome.toLowerCase()}</span>
        </td>
        <td className='number mono'>{request.responseStatus}</td>
        <td className='number'>{request.durationMs}</td>
        <td className='agent'>{request.userAgent}</td>
    </tr>
);

export default React.memo(RequestsTableRow);
