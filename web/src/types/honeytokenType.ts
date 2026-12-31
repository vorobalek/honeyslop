import { HoneytokenFieldType } from './honeytokenFieldType';

export interface HoneytokenType {
    id: number;
    value: string;
    fields: HoneytokenFieldType[];
    createdBy: string | null;
    createdAt: string;
    searching: boolean;
    requests: number;
    lastSeenAt: string | null;
}
