import { EntryAddressType } from './entryAddressType';

export interface EntryRequestType extends EntryAddressType {
    headers: string | null;
    body: string | null;
}
