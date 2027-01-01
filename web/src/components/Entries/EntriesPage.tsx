import { useTitle } from '../../hooks/useTitle';
import PageNotice from '../Common/PageNotice';
import EntriesPanel from './EntriesPanel';
import React from 'react';

const EntriesPage: React.FC = () => {
    useTitle('Entries');
    return (
        <>
            <PageNotice />
            <EntriesPanel
                path='/'
                honeytokenId={null}
            />
        </>
    );
};

export default React.memo(EntriesPage);
