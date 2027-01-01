import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { confirmAction } from '../../lib/confirmation';
import { invokeHub } from '../../lib/hubConnection';
import { navigate } from '../../lib/navigation';
import { postNotice } from '../../lib/noticeStore';
import { EntryChangeType } from '../../types/entryChangeType';
import { changedNotice } from '../ResponseChange/changedNotice';
import React from 'react';

type EntryHoneytokenButtonProps = {
    id: number;
};

const EntryHoneytokenButton: React.FC<EntryHoneytokenButtonProps> = ({ id }) => {
    const { canOperate } = useSession();
    const regenerate = async () => {
        const confirmed = await confirmAction({
            question: 'Generate this response again with a honeytoken?',
            detail: 'The model writes a new response in place of this one. If it leaves the honeytoken out of every attempt, the new response is served without one.',
            button: 'Regenerate',
        });
        if (!confirmed) return;
        const change = await invokeHub<EntryChangeType>('regenerateWithHoneytoken', id);
        if (!change.changed) {
            postNotice(Object.values(change.errors).join(' '));
            return;
        }
        navigate(`/entries/${change.ids[0]}`);
        postNotice(changedNotice('regenerate', change.ids.length));
    };
    return (
        <button
            type='button'
            disabled={!canOperate}
            title={canOperate ? undefined : 'Sign in to change responses'}
            onClick={() => perform(regenerate)}
        >
            Regenerate with a honeytoken
        </button>
    );
};

export default React.memo(EntryHoneytokenButton);
