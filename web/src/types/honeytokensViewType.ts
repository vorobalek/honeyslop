import { HoneytokenType } from './honeytokenType';
import { PagedType } from './pagedType';

export interface HoneytokensViewType {
    honeytokens: PagedType<HoneytokenType>;
    asOf: string;
}
