import { useAutoFilter } from '../../hooks/useAutoFilter';
import { useSession } from '../../hooks/useSession';
import { ORIGIN_CHOICE, STATE_CHOICE } from '../../lib/filterChoices';
import Link from '../Common/Link';
import ChoiceFilter from './ChoiceFilter';
import React from 'react';

type EntryFiltersProps = {
    path: string;
    prefix: string;
    host: string;
    target: string;
    state: string;
    origin: string;
};

const EntryFilters: React.FC<EntryFiltersProps> = ({ path, prefix, host, target, state, origin }) => {
    const { canOperate } = useSession();
    const filter = useAutoFilter(path, { Host: host, Target: target, State: state, Origin: origin }, prefix);
    return (
        <form
            key={filter.formKey}
            className='filters'
            method='get'
            onInput={filter.onInput}
            onSubmit={filter.onSubmit}
        >
            <label>
                Host{' '}
                <input
                    type='search'
                    name='Host'
                    defaultValue={host}
                    placeholder='contains'
                />
            </label>
            <label>
                Path{' '}
                <input
                    type='search'
                    name='Target'
                    defaultValue={target}
                    placeholder='contains'
                />
            </label>
            <ChoiceFilter
                choice={STATE_CHOICE}
                value={state}
                onPick={filter.schedule}
            />
            {canOperate && (
                <ChoiceFilter
                    choice={ORIGIN_CHOICE}
                    value={origin}
                    onPick={filter.schedule}
                />
            )}
            <Link
                className='button-link'
                to={path}
                keepScroll={prefix !== ''}
            >
                Reset
            </Link>
        </form>
    );
};

export default React.memo(EntryFilters);
