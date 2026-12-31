import { HoneytokenChangeType } from '../types/honeytokenChangeType';
import { HoneytokenFieldType } from '../types/honeytokenFieldType';
import { TextEncodingType } from '../types/textEncodingType';
import { confirmAction } from './confirmation';
import { invokeHub } from './hubConnection';

export const HONEYTOKEN_FIELDS: readonly HoneytokenFieldType[] = [
    'Host',
    'Path',
    'Query',
    'Headers',
    'Cookies',
    'Body',
];

export function fieldsLabel(fields: readonly HoneytokenFieldType[]): string {
    if (fields.length === HONEYTOKEN_FIELDS.length) return 'Everywhere';
    return fields.length === 0 ? 'Nowhere' : fields.join(', ');
}

const ENCODINGS: Readonly<Record<TextEncodingType, string>> = {
    Url: 'percent-encoding',
    Json: 'JSON escapes',
    Base64: 'Base64',
    Jwt: 'JWT',
};

export function encodingsLabel(encodings: readonly TextEncodingType[]): string {
    return [...encodings]
        .reverse()
        .map((encoding) => ENCODINGS[encoding])
        .join(' in ');
}

export function createHoneytoken(value: string, fields: HoneytokenFieldType[]): Promise<HoneytokenChangeType> {
    return invokeHub<HoneytokenChangeType>('createHoneytoken', value, fields);
}

export function saveHoneytokenFields(id: number, fields: HoneytokenFieldType[]): Promise<HoneytokenChangeType> {
    return invokeHub<HoneytokenChangeType>('setHoneytokenFields', id, fields);
}

export async function deleteHoneytokens(ids: number[]): Promise<number | null> {
    const one = ids.length === 1;
    const confirmed = await confirmAction({
        question: one ? 'Delete this honeytoken?' : `Delete ${ids.length} honeytokens?`,
        detail: `${one ? 'It is' : 'They are'} no longer looked for, and which requests had ${one ? 'it' : 'them'} is forgotten. The requests stay.`,
        button: 'Delete',
    });
    return confirmed ? invokeHub<number>('deleteHoneytokens', ids) : null;
}

export function deletedNotice(count: number): string {
    return `Deleted ${count} ${count === 1 ? 'honeytoken' : 'honeytokens'}.`;
}
