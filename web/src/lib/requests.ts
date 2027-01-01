import { confirmAction } from './confirmation';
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
