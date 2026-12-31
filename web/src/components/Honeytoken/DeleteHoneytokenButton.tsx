import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { deletedNotice, deleteHoneytokens } from '../../lib/honeytokens';
import { navigate } from '../../lib/navigation';
import { postNotice } from '../../lib/noticeStore';
import React from 'react';

type DeleteHoneytokenButtonProps = {
    id: number;
};

const DeleteHoneytokenButton: React.FC<DeleteHoneytokenButtonProps> = ({ id }) => {
    const { canOperate } = useSession();
    const remove = async () => {
        const count = await deleteHoneytokens([id]);
        if (count === null) return;
        navigate('/tokens');
        postNotice(deletedNotice(count));
    };
    return (
        <button
            type='button'
            className='danger'
            disabled={!canOperate}
            title={canOperate ? undefined : 'Sign in to delete honeytokens'}
            onClick={() => perform(remove)}
        >
            Delete
        </button>
    );
};

export default React.memo(DeleteHoneytokenButton);
