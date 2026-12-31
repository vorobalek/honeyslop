import { useSelectionSize } from '../../hooks/useSelection';
import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { DeleteRecords } from '../../lib/deletion';
import { postNotice } from '../../lib/noticeStore';
import { SelectionStore } from '../../lib/selectionStore';
import React from 'react';

type DeleteSelectedButtonProps = {
    selection: SelectionStore;
    kind: string;
    remove: DeleteRecords;
};

const DeleteSelectedButton: React.FC<DeleteSelectedButtonProps> = ({ selection, kind, remove }) => {
    const { canOperate } = useSession();
    const selected = useSelectionSize(selection);
    const removeSelected = async () => {
        const notice = await remove(selection.ids());
        if (notice === null) return;
        selection.replace([]);
        postNotice(notice);
    };
    return (
        <button
            type='button'
            className='danger'
            disabled={!canOperate || selected === 0}
            title={canOperate ? undefined : `Sign in to delete ${kind}`}
            onClick={() => perform(removeSelected)}
        >
            {selected > 0 ? `Delete ${selected} selected` : 'Delete selected'}
        </button>
    );
};

export default React.memo(DeleteSelectedButton);
