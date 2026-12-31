import { useWatched } from '../../hooks/useWatched';
import { entryStateBadge } from '../../lib/badges';
import { pathOrId } from '../../lib/entries';
import { Watch } from '../../lib/watchStore';
import { EntryViewType } from '../../types/entryViewType';
import ForStaticBadge from '../Common/ForStaticBadge';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import React from 'react';

type EntryHeadingProps = {
    watch: Watch<EntryViewType>;
};

const EntryHeading: React.FC<EntryHeadingProps> = ({ watch }) => {
    const state = useWatched(watch, (view) => view.state);
    const method = useWatched(watch, (view) => view.entry.method);
    const host = useWatched(watch, (view) => view.entry.host);
    const target = useWatched(watch, (view) => pathOrId(view.entry));
    const notes = useWatched(watch, (view) => view.notes);
    const honeytokens = useWatched(watch, (view) => view.honeytokens);
    const forStatic = useWatched(watch, (view) => view.entry.forStatic);
    return (
        <h1 className='request-line'>
            <span className={entryStateBadge(state)}>{state.toLowerCase()}</span>
            <span className='mono'>{method}</span>
            <span className='mono host'>
                {host !== null && (
                    <HoneytokenText
                        text={host}
                        marks={notes.host.marks}
                        honeytokens={honeytokens}
                    />
                )}
            </span>
            <span className='mono target'>
                {host !== null ? (
                    <HoneytokenText
                        text={target}
                        marks={notes.target.marks}
                        honeytokens={honeytokens}
                    />
                ) : (
                    target
                )}
            </span>
            {forStatic && <ForStaticBadge />}
        </h1>
    );
};

export default React.memo(EntryHeading);
