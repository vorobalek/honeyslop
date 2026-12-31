import { useTitle } from '../../hooks/useTitle';
import { useWatched } from '../../hooks/useWatched';
import { deleteRequests } from '../../lib/requests';
import { Watch } from '../../lib/watchStore';
import { RequestDetailsType } from '../../types/requestDetailsType';
import DeleteButton from '../Common/DeleteButton';
import Link from '../Common/Link';
import PageNotice from '../Common/PageNotice';
import DecodedTexts from '../Honeytoken/DecodedTexts';
import HoneytokenSelection from '../Honeytoken/HoneytokenSelection';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import RequestHeaders from './RequestHeaders';
import RequestHeading from './RequestHeading';
import RequestMeta from './RequestMeta';
import RequestResponse from './RequestResponse';
import React from 'react';

type RequestDetailsProps = {
    watch: Watch<RequestDetailsType>;
};

const RequestDetails: React.FC<RequestDetailsProps> = ({ watch }) => {
    const record = useWatched(watch, (view) => view.request);
    const country = useWatched(watch, (view) => view.country);
    const favorite = useWatched(watch, (view) => view.favorite);
    const found = useWatched(watch, (view) => view.found);
    const headers = useWatched(watch, (view) => view.headers);
    const notes = useWatched(watch, (view) => view.notes);
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    useTitle(`${record.method} ${record.host}${record.target}`);
    return (
        <>
            <p className='back'>
                <Link to='/requests'>← All requests</Link>
                {' · '}
                <Link
                    to={`/clients/${encodeURIComponent(record.clientIp)}`}
                >{`everything from ${record.clientIp}`}</Link>
            </p>
            <PageNotice />
            <RequestHeading
                record={record}
                host={notes.host.marks}
                target={notes.target.marks}
                found={found}
                honeytokens={honeytokens}
            />
            <DecodedTexts
                texts={notes.target.decoded}
                honeytokens={honeytokens}
            />
            <div className='actions'>
                <DeleteButton
                    id={record.id}
                    kind='requests'
                    remove={deleteRequests}
                    listPath='/requests'
                />
            </div>
            <RequestMeta
                record={record}
                country={country}
                favorite={favorite}
                found={found}
            />
            <RequestHeaders
                headers={headers}
                honeytokens={honeytokens}
            />
            {record.body && (
                <>
                    <h2>Request body</h2>
                    <pre className='code body'>
                        <HoneytokenText
                            text={record.body}
                            marks={notes.body.marks}
                            honeytokens={honeytokens}
                        />
                    </pre>
                    <DecodedTexts
                        texts={notes.body.decoded}
                        honeytokens={honeytokens}
                    />
                </>
            )}
            <RequestResponse watch={watch} />
            <HoneytokenSelection honeytokens={honeytokens} />
        </>
    );
};

export default React.memo(RequestDetails);
