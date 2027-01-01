import { FilterValues, useAutoFilter } from '../../hooks/useAutoFilter';
import { METHOD_CHOICE, OUTCOME_CHOICE } from '../../lib/filterChoices';
import Link from '../Common/Link';
import ChoiceFilter from './ChoiceFilter';
import React from 'react';

type RequestFiltersProps = {
    path: string;
    clientIp: string;
    clientIpLocked: boolean;
    method: string;
    host: string;
    target: string;
    outcome: string;
    entryId: number | null;
};

const RequestFilters: React.FC<RequestFiltersProps> = ({
    path,
    clientIp,
    clientIpLocked,
    method,
    host,
    target,
    outcome,
    entryId,
}) => {
    const applied: FilterValues = { Method: method, Host: host, Target: target, Outcome: outcome };
    if (!clientIpLocked) applied.ClientIp = clientIp;
    if (entryId !== null) applied.EntryId = String(entryId);
    const filter = useAutoFilter(path, applied);
    return (
        <form
            key={filter.formKey}
            className='filters'
            method='get'
            onInput={filter.onInput}
            onSubmit={filter.onSubmit}
        >
            <label>
                Client IP{' '}
                <input
                    type='search'
                    name='ClientIp'
                    defaultValue={clientIp}
                    placeholder='exact'
                    disabled={clientIpLocked}
                />
            </label>
            <ChoiceFilter
                choice={METHOD_CHOICE}
                value={method}
                onPick={filter.schedule}
            />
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
                choice={OUTCOME_CHOICE}
                value={outcome}
                onPick={filter.schedule}
            />
            {entryId !== null && (
                <input
                    type='hidden'
                    name='EntryId'
                    value={entryId}
                />
            )}
            <Link
                className='button-link'
                to={path}
            >
                Reset
            </Link>
        </form>
    );
};

export default React.memo(RequestFilters);
