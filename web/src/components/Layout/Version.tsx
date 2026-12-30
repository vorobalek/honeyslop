import CommitLink from '../Common/CommitLink';
import VersionsDialog from './VersionsDialog';
import React, { useState } from 'react';

const Version: React.FC = () => {
    const [open, setOpen] = useState(false);
    return (
        <span className='version'>
            <CommitLink
                commit={import.meta.env.HONEYSLOP_COMMIT || null}
                fallback='GitHub'
            />
            <button
                type='button'
                className='help'
                aria-label='Versions of the components'
                aria-haspopup='dialog'
                onClick={() => setOpen(true)}
            >
                ?
            </button>
            {open && <VersionsDialog onClose={() => setOpen(false)} />}
        </span>
    );
};

export default React.memo(Version);
