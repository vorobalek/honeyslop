import { HoneytokenColumnType } from './honeytokenColumnType';
import { SortingType } from './sortingType';

export interface HoneytokensQueryType {
    search: string | null;
    sort: SortingType<HoneytokenColumnType> | null;
    page: number;
}
