import { confirmAction } from './confirmation';
import { LOGGED_METHODS } from './constants';
import { invokeHub } from './hubConnection';

export async function deleteRequests(ids: number[]): Promise<string | null> {
    const one = ids.length === 1;
    const confirmed = await confirmAction({
        question: one ? 'Delete this request?' : `Delete ${ids.length} requests?`,
        detail: `${one ? 'It disappears' : 'They disappear'} from the log and from every count for good. The entries and the learned delays stay.`,
        button: 'Delete',
    });
    if (!confirmed) return null;
    const count = await invokeHub<number>('deleteRequests', ids);
    return `Deleted ${count} ${count === 1 ? 'request' : 'requests'}.`;
}

const NAMED_METHODS = 2;

export function methodsOf(value: string): string[] {
    const asked = value.toUpperCase().split(',');
    return LOGGED_METHODS.filter((method) => asked.includes(method));
}

// All of them is no filter: scanners also send methods that are not on the list.
export function methodsValue(methods: readonly string[]): string {
    return methods.length === LOGGED_METHODS.length ? '' : methods.join(',');
}

export function methodsLabel(methods: readonly string[]): string {
    if (methodsValue(methods) === '') return 'any';
    return methods.length <= NAMED_METHODS ? methods.join(', ') : `${methods.length} methods`;
}
