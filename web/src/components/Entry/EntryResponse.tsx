import { useWatched } from '../../hooks/useWatched';
import { Watch } from '../../lib/watchStore';
import { EntryViewType } from '../../types/entryViewType';
import ResponseContent from '../Common/ResponseContent';
import React from 'react';

type EntryResponseProps = {
    watch: Watch<EntryViewType>;
};

const EntryResponse: React.FC<EntryResponseProps> = ({ watch }) => {
    const id = useWatched(watch, (view) => view.entry.id);
    const status = useWatched(watch, (view) => view.entry.responseStatus);
    const headers = useWatched(watch, (view) => view.entry.responseHeaders);
    const body = useWatched(watch, (view) => view.entry.responseBody);
    const notes = useWatched(watch, (view) => view.notes.response);
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    const canPreview = useWatched(watch, (view) => view.canPreview);
    if (status === null) return null;
    return (
        <ResponseContent
            headers={headers}
            body={body ?? ''}
            notes={notes}
            honeytokens={honeytokens}
            previewOf={canPreview ? id : null}
        />
    );
};

export default React.memo(EntryResponse);
