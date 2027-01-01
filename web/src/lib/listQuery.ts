import { SortDirectionType } from '../types/sortDirectionType';
import { SortingType } from '../types/sortingType';
import { currentLocation } from './navigation';

export type QueryValues = Record<string, string | number | null | undefined>;

function withSearch(path: string, query: URLSearchParams): string {
    const search = query.toString();
    return search ? `${path}${path.includes('?') ? '&' : '?'}${search}` : path;
}

export function href(path: string, values: QueryValues, prefix = ''): string {
    const query = new URLSearchParams();
    for (const [key, value] of Object.entries(values)) {
        if (value !== null && value !== undefined && value !== '') query.set(prefix + key, String(value));
    }
    return withSearch(path, query);
}

// Two lists on a page share its query: the names of one of them start with a prefix, which ends with a dot.
function prefixOf(name: string): string {
    return name.slice(0, name.indexOf('.') + 1);
}

export function ownQuery(query: URLSearchParams, prefix: string): URLSearchParams {
    const own = new URLSearchParams();
    query.forEach((value, name) => {
        if (prefixOf(name) === prefix) own.append(name.slice(prefix.length), value);
    });
    return own;
}

// The path of a list with what the other list on the page is asked for.
export function listPath(path: string, query: URLSearchParams, prefix: string): string {
    const others = new URLSearchParams();
    query.forEach((value, name) => {
        if (prefixOf(name) !== prefix) others.append(name, value);
    });
    return withSearch(path.split('?')[0], others);
}

export function textParam(query: URLSearchParams, name: string): string {
    return query.get(name) ?? '';
}

export function oneOf<T extends string>(query: URLSearchParams, name: string, values: readonly T[]): T | null {
    const value = query.get(name);
    return values.includes(value as T) ? (value as T) : null;
}

export function numberParam(query: URLSearchParams, name: string): number | null {
    const value = Number.parseInt(query.get(name) ?? '', 10);
    return Number.isFinite(value) ? value : null;
}

export function pageParam(query: URLSearchParams): number {
    const page = numberParam(query, 'p');
    return page !== null && page > 0 ? page : 0;
}

export function sortingParam<TColumn extends string>(
    query: URLSearchParams,
    columns: readonly TColumn[],
): SortingType<TColumn> | null {
    const column = oneOf(query, 'Sort', columns);
    if (column === null) return null;
    return { column, direction: query.get('Dir') === 'Desc' ? 'Desc' : 'Asc' };
}

export function listValues(filter: QueryValues, sorting: SortingType<string> | null, page: number): QueryValues {
    return { ...filter, Sort: sorting?.column, Dir: sorting?.direction, p: page > 0 ? page : null };
}

export function sortHref(
    path: string,
    filter: QueryValues,
    column: string,
    current: SortDirectionType | null,
    prefix = '',
): string {
    if (current === 'Desc') return href(path, filter, prefix);
    return href(path, { ...filter, Sort: column, Dir: current === null ? 'Asc' : 'Desc' }, prefix);
}

export function directionOf(sorting: SortingType<string> | null, column: string): SortDirectionType | null {
    return sorting?.column === column ? sorting.direction : null;
}

export function currentQuery(): URLSearchParams {
    return new URLSearchParams(currentLocation().search);
}

export function currentSorting(prefix = ''): QueryValues {
    const query = ownQuery(currentQuery(), prefix);
    return { Sort: query.get('Sort'), Dir: query.get('Dir') };
}

export function pagerLabels(sorted: boolean, newer: string): { previous: string; next: string } {
    return sorted ? { previous: '← Previous', next: 'Next →' } : { previous: newer, next: 'Older →' };
}

export function firstPageHref(prefix = ''): string {
    const query = currentQuery();
    query.delete(`${prefix}p`);
    return withSearch(currentLocation().path, query);
}
