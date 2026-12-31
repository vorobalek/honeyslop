import { HoneytokenFieldType } from './honeytokenFieldType';

export interface RequestHoneytokenType {
    id: number;
    value: string;
    found: HoneytokenFieldType[];
}
