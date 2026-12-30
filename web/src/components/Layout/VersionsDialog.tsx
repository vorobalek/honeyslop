import { useWatchLater } from '../../hooks/useWatchLater';
import { useWatchPresence } from '../../hooks/useWatched';
import VersionsTable from './VersionsTable';
import React, { useEffect, useRef } from 'react';

type VersionsDialogProps = {
    onClose: () => void;
};

const VersionsDialog: React.FC<VersionsDialogProps> = ({ onClose }) => {
    const dialog = useRef<HTMLDialogElement>(null);
    const [watch, loaded] = useWatchLater({ view: 'versions' });
    const presence = useWatchPresence(watch);

    useEffect(() => {
        if (dialog.current?.open === false) dialog.current.showModal();
    }, []);

    return (
        <dialog
            className='versions'
            aria-label='Versions'
            closedby='any'
            ref={dialog}
            onClose={onClose}
        >
            <p className='dialog-title'>Versions</p>
            {!loaded && <p className='hint'>Loading…</p>}
            {loaded && presence !== 'present' && <p className='error'>The versions failed to load.</p>}
            {presence === 'present' && <VersionsTable watch={watch} />}
            <div className='actions'>
                <button
                    type='button'
                    autoFocus
                    onClick={() => dialog.current?.close()}
                >
                    Close
                </button>
            </div>
        </dialog>
    );
};

export default React.memo(VersionsDialog);
