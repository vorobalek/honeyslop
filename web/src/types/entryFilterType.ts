import { EntryOriginType } from './entryOriginType';
import { EntryStateType } from './entryStateType';

export interface EntryFilterType {
    host: string | null;
    target: string | null;
    state: EntryStateType | null;
    origin: EntryOriginType | null;
    honeytokenId: number | null;
}
