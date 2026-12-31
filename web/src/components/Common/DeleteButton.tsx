import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { DeleteRecords } from '../../lib/deletion';
import { navigate } from '../../lib/navigation';
import { postNotice } from '../../lib/noticeStore';
import React from 'react';

type DeleteButtonProps = {
    id: number;
    kind: string;
    remove: DeleteRecords;
    listPath: string;
};

const DeleteButton: React.FC<DeleteButtonProps> = ({ id, kind, remove, listPath }) => {
    const { canOperate } = useSession();
    const removeOne = async () => {
        const notice = await remove([id]);
        if (notice === null) return;
        navigate(listPath);
        postNotice(notice);
    };
    return (
        <button
            type='button'
            className='danger'
            disabled={!canOperate}
            title={canOperate ? undefined : `Sign in to delete ${kind}`}
            onClick={() => perform(removeOne)}
        >
            Delete
        </button>
    );
};

export default React.memo(DeleteButton);
