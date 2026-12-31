import { display } from '../../lib/time';
import { CountryType } from '../../types/countryType';
import { HoneytokenMatchType } from '../../types/honeytokenMatchType';
import { RequestRecordType } from '../../types/requestRecordType';
import ClientIp from '../Common/ClientIp';
import Link from '../Common/Link';
import HoneytokenMark from '../Honeytoken/HoneytokenMark';
import React from 'react';

type RequestMetaProps = {
    record: RequestRecordType;
    country: CountryType | null;
    favorite: boolean;
    found: HoneytokenMatchType[];
};

const RequestMeta: React.FC<RequestMetaProps> = ({ record, country, favorite, found }) => (
    <dl className='meta'>
        <dt>Received</dt>
        <dd>{`${display(record.receivedAt)} UTC`}</dd>
        <dt>Client</dt>
        <dd className='mono'>
            <ClientIp
                ip={record.clientIp}
                country={country}
                favorite={favorite}
            />
        </dd>
        <dt>Response</dt>
        <dd className='mono'>{`${record.responseStatus} in ${record.durationMs}ms`}</dd>
        <dt>Cache entry</dt>
        <dd>
            {record.entryId !== null ? <Link to={`/entries/${record.entryId}`}>{`entry ${record.entryId}`}</Link> : '—'}
        </dd>
        {found.length > 0 && (
            <>
                <dt>Honeytokens</dt>
                <dd>
                    {found.map((match) => (
                        <div key={match.honeytoken.id}>
                            <span className='mono'>
                                <HoneytokenMark
                                    hits={[{ honeytokenId: match.honeytoken.id, encodings: [], decoded: null }]}
                                    honeytokens={[match.honeytoken]}
                                    text={match.honeytoken.value}
                                />
                            </span>
                            <span className='hint'>{` in ${match.found.join(', ')}`}</span>
                        </div>
                    ))}
                </dd>
            </>
        )}
        <dt>Answered by</dt>
        <dd className='mono'>{record.instance ?? '—'}</dd>
    </dl>
);

export default React.memo(RequestMeta);
