import { useWatched } from '../../hooks/useWatched';
import { noiseLabel, noiseSize } from '../../lib/noise';
import { Watch } from '../../lib/watchStore';
import { RequestDetailsType } from '../../types/requestDetailsType';
import { RequestRecordType } from '../../types/requestRecordType';
import { SentResponseType } from '../../types/sentResponseType';
import ResponseContent from '../Common/ResponseContent';
import React from 'react';

type RequestResponseProps = {
    watch: Watch<RequestDetailsType>;
};

const CLIENT_CLOSED_REQUEST = 499;

function note(record: RequestRecordType, response: SentResponseType | null): string | null {
    if (response === null) {
        if (record.outcome === 'Waiting') return 'Not answered yet.';
        if (record.outcome === 'Error') return 'The trap failed and sent an empty response.';
        if (record.outcome === 'Abandoned') return 'The client left before anything was sent.';
        return 'The response is no longer stored.';
    }
    const noise =
        response.noise === null
            ? record.outcome === 'Noise'
                ? 'Noise: compressed zero bytes instead of a response.'
                : null
            : `Noise, ${noiseLabel(response.noise)}: ${noiseSize(response.noise)} of zero bytes instead of a response.`;
    if (record.responseStatus !== CLIENT_CLOSED_REQUEST) return noise;
    const left =
        record.responseStarted === null
            ? 'The client left early. Whether it got anything of this was not recorded.'
            : 'The client left before all of this was sent.';
    return noise === null ? left : `${noise} ${left}`;
}

const RequestResponse: React.FC<RequestResponseProps> = ({ watch }) => {
    const record = useWatched(watch, (view) => view.request);
    const response = useWatched(watch, (view) => view.response);
    const notes = useWatched(watch, (view) => view.notes.response);
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    const text = note(record, response);
    return (
        <>
            {text !== null && (
                <>
                    <h2>Response</h2>
                    <p className='muted'>{text}</p>
                </>
            )}
            {response !== null && (
                <ResponseContent
                    headers={response.headers}
                    body={response.body}
                    notes={notes}
                    honeytokens={honeytokens}
                    previewOf={null}
                />
            )}
        </>
    );
};

export default React.memo(RequestResponse);
