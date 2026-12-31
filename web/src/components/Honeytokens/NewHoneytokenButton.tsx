import { useSession } from '../../hooks/useSession';
import { navigate } from '../../lib/navigation';
import { postNotice } from '../../lib/noticeStore';
import HoneytokenDialog from '../Honeytoken/HoneytokenDialog';
import React, { useState } from 'react';

function showCreated(id: number): void {
    navigate(`/tokens/${id}`);
    postNotice('The honeytoken is created. The requests logged before it are being searched.');
}

const NewHoneytokenButton: React.FC = () => {
    const { canOperate } = useSession();
    const [open, setOpen] = useState(false);
    return (
        <>
            <button
                type='button'
                disabled={!canOperate}
                title={canOperate ? undefined : 'Sign in to create honeytokens'}
                onClick={() => setOpen(true)}
            >
                New honeytoken
            </button>
            {open && (
                <HoneytokenDialog
                    value=''
                    onCreated={showCreated}
                    onClose={() => setOpen(false)}
                />
            )}
        </>
    );
};

export default React.memo(NewHoneytokenButton);
