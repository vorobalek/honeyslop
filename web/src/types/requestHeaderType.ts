import { TextNotesType } from './textNotesType';

export interface RequestHeaderType {
    name: string;
    value: string;
    hidden: boolean;
    notes: TextNotesType;
}
