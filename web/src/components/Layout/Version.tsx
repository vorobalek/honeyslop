import { useServedCommit } from '../../hooks/useServedCommit';
import CommitLink from '../Common/CommitLink';
import VersionsDialog from './VersionsDialog';
import React, { useState } from 'react';

const Version: React.FC = () => {
    const { commit, outdated } = useServedCommit();
    const [open, setOpen] = useState(false);
    return (
        <span className='version'>
            <CommitLink
                commit={commit}
                fallback='GitHub'
            />
            {outdated && (
                <button
                    type='button'
                    className='link'
                    title='This page still runs the previous version'
                    onClick={() => window.location.reload()}
                >
                    Reload
                </button>
            )}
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
