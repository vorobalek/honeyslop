import { useTitle } from '../../hooks/useTitle';
import { useWatched } from '../../hooks/useWatched';
import { hasRequest, requestLine } from '../../lib/entries';
import { href } from '../../lib/listQuery';
import { Watch } from '../../lib/watchStore';
import { EntryViewType } from '../../types/entryViewType';
import Link from '../Common/Link';
import PageNotice from '../Common/PageNotice';
import HoneytokenSelection from '../Honeytoken/HoneytokenSelection';
import EntryActions from './EntryActions';
import EntryHeading from './EntryHeading';
import EntryMeta from './EntryMeta';
import EntryOutput from './EntryOutput';
import EntryRequest from './EntryRequest';
import EntryResponse from './EntryResponse';
import EntryStateNotice from './EntryStateNotice';
import React from 'react';

type EntryDetailsProps = {
    id: number;
    watch: Watch<EntryViewType>;
};

const EntryDetails: React.FC<EntryDetailsProps> = ({ id, watch }) => {
    const state = useWatched(watch, (view) => view.state);
    const title = useWatched(watch, (view) => requestLine(view.entry));
    const withRequest = useWatched(watch, (view) => hasRequest(view.entry));
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    useTitle(title);
    return (
        <>
            <p className='back'>
                <Link to='/'>← All entries</Link>
            </p>
            <PageNotice />
            <EntryStateNotice watch={watch} />
            <EntryHeading watch={watch} />
            <EntryActions
                id={id}
                watch={watch}
            />
            <p>
                <Link to={href('/requests', { EntryId: id })}>Every request answered with this entry →</Link>
            </p>
            <EntryMeta watch={watch} />
            {state === 'Generating' && <EntryOutput watch={watch} />}
            {withRequest && <EntryRequest watch={watch} />}
            <EntryResponse watch={watch} />
            <HoneytokenSelection honeytokens={honeytokens} />
        </>
    );
};

export default React.memo(EntryDetails);
