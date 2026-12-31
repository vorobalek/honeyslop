import { useWatched } from '../../hooks/useWatched';
import { Watch } from '../../lib/watchStore';
import { EntryViewType } from '../../types/entryViewType';
import { TextNotesType } from '../../types/textNotesType';
import DecodedTexts from '../Honeytoken/DecodedTexts';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import React from 'react';

type EntryRequestProps = {
    watch: Watch<EntryViewType>;
};

const EntryRequest: React.FC<EntryRequestProps> = ({ watch }) => {
    const method = useWatched(watch, (view) => view.entry.method);
    const target = useWatched(watch, (view) => view.entry.target);
    const host = useWatched(watch, (view) => view.entry.host);
    const headers = useWatched(watch, (view) => view.entry.requestHeaders);
    const body = useWatched(watch, (view) => view.entry.requestBody);
    const notes = useWatched(watch, (view) => view.notes);
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    const show = (text: string | null, { marks }: TextNotesType) => (
        <HoneytokenText
            text={text ?? ''}
            marks={marks}
            honeytokens={honeytokens}
        />
    );
    return (
        <>
            <h2>Request that triggered the generation</h2>
            <pre className='code'>
                {`${method} `}
                {show(target, notes.target)}
                {' HTTP/1.1\nHost: '}
                {show(host, notes.host)}
                {'\n'}
                {show(headers, notes.requestHeaders)}
                {'\n'}
                {show(body, notes.requestBody)}
            </pre>
            {[notes.target, notes.requestHeaders, notes.requestBody].map(({ decoded }, index) => (
                <DecodedTexts
                    key={index}
                    texts={decoded}
                    honeytokens={honeytokens}
                />
            ))}
        </>
    );
};

export default React.memo(EntryRequest);
