import { useAutoFilter } from '../../hooks/useAutoFilter';
import Link from '../Common/Link';
import React from 'react';

type HoneytokensFilterProps = {
    search: string;
};

const HoneytokensFilter: React.FC<HoneytokensFilterProps> = ({ search }) => {
    const filter = useAutoFilter('/tokens', { Search: search });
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
                Honeytoken{' '}
                <input
                    type='search'
                    name='Search'
                    defaultValue={search}
                    placeholder='contains'
                />
            </label>
            <Link
                className='button-link'
                to='/tokens'
            >
                Reset
            </Link>
        </form>
    );
};

export default React.memo(HoneytokensFilter);
