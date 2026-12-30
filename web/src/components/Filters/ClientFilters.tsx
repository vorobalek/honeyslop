import { currentSorting, href } from '../../lib/listQuery';
import { navigate } from '../../lib/navigation';
import React from 'react';

const PERIODS: ReadonlyArray<[string, string]> = [
    ['1', '24 hours'],
    ['7', '7 days'],
    ['30', '30 days'],
    ['0', 'all history'],
];

type ClientFiltersProps = {
    days: number;
    favoritesOnly: boolean;
};

const ClientFilters: React.FC<ClientFiltersProps> = ({ days, favoritesOnly }) => {
    const apply = (nextDays: string | number, nextFavoritesOnly: boolean) =>
        navigate(href('/clients', { ...currentSorting(), Days: nextDays, Favorites: nextFavoritesOnly ? 1 : null }), {
            replace: true,
        });
    return (
        <form
            className='filters'
            method='get'
            onSubmit={(event) => event.preventDefault()}
        >
            <label>
                Seen within
                <select
                    name='Days'
                    value={days <= 0 ? '0' : String(days)}
                    onChange={(event) => apply(event.target.value, favoritesOnly)}
                >
                    {PERIODS.map(([value, label]) => (
                        <option
                            key={value}
                            value={value}
                        >
                            {label}
                        </option>
                    ))}
                </select>
            </label>
            <label className='checkbox'>
                <input
                    type='checkbox'
                    name='Favorites'
                    checked={favoritesOnly}
                    onChange={(event) => apply(days, event.target.checked)}
                />
                Favorites only
            </label>
        </form>
    );
};

export default React.memo(ClientFilters);
