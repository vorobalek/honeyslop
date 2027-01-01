import { useAutoFilter } from '../../hooks/useAutoFilter';
import { useSession } from '../../hooks/useSession';
import { ENTRY_ORIGIN_LABELS, ENTRY_ORIGINS, ENTRY_STATES } from '../../lib/constants';
import { EntryOriginType } from '../../types/entryOriginType';
import { EntryStateType } from '../../types/entryStateType';
import Link from '../Common/Link';
import React from 'react';

type EntryFiltersProps = {
    path: string;
    prefix: string;
    host: string;
    target: string;
    state: EntryStateType | null;
    origin: EntryOriginType | null;
};

const EntryFilters: React.FC<EntryFiltersProps> = ({ path, prefix, host, target, state, origin }) => {
    const { canOperate } = useSession();
    const filter = useAutoFilter(
        path,
        { Host: host, Target: target, State: state ?? '', Origin: origin ?? '' },
        prefix,
    );
    return (
        <form
            key={filter.formKey}
            className='filters'
            method='get'
            onInput={filter.onInput}
            onChange={filter.onChange}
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
            <label>
                State
                <select
                    name='State'
                    defaultValue={state ?? ''}
                >
                    <option value=''>any</option>
                    {ENTRY_STATES.map((value) => (
                        <option
                            key={value}
                            value={value}
                        >
                            {value.toLowerCase()}
                        </option>
                    ))}
                </select>
            </label>
            {canOperate && (
                <label>
                    Written
                    <select
                        name='Origin'
                        defaultValue={origin ?? ''}
                    >
                        <option value=''>any</option>
                        {ENTRY_ORIGINS.map((value) => (
                            <option
                                key={value}
                                value={value}
                            >
                                {ENTRY_ORIGIN_LABELS[value]}
                            </option>
                        ))}
                    </select>
                </label>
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
