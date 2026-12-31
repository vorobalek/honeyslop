import { useSelectionSize } from '../../hooks/useSelection';
import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { deletedNotice, deleteHoneytokens } from '../../lib/honeytokens';
import { postNotice } from '../../lib/noticeStore';
import { SelectionStore } from '../../lib/selectionStore';
import React from 'react';

type DeleteSelectedButtonProps = {
    selection: SelectionStore;
};

const DeleteSelectedButton: React.FC<DeleteSelectedButtonProps> = ({ selection }) => {
    const { canOperate } = useSession();
    const selected = useSelectionSize(selection);
    const remove = async () => {
        const count = await deleteHoneytokens(selection.ids());
        if (count === null) return;
        selection.replace([]);
        postNotice(deletedNotice(count));
    };
    return (
        <button
            type='button'
            className='danger'
            disabled={!canOperate || selected === 0}
            title={canOperate ? undefined : 'Sign in to delete honeytokens'}
            onClick={() => perform(remove)}
        >
            {selected > 0 ? `Delete ${selected} selected` : 'Delete selected'}
        </button>
    );
};

export default React.memo(DeleteSelectedButton);
