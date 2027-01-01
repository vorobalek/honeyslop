import { SelectionStore } from '../../lib/selectionStore';
import { Watch } from '../../lib/watchStore';
import { EntriesViewType } from '../../types/entriesViewType';
import { EntryFilterType } from '../../types/entryFilterType';
import ChangeSelectedButton from './ChangeSelectedButton';
import EntriesCount from './EntriesCount';
import ExpireAllButton from './ExpireAllButton';
import ExpireMatchingButton from './ExpireMatchingButton';
import ExpireSelectedButton from './ExpireSelectedButton';
import NewEntryButton from './NewEntryButton';
import React from 'react';

type EntriesActionsProps = {
    watch: Watch<EntriesViewType>;
    selection: SelectionStore;
    filter: EntryFilterType;
    prefix: string;
};

const EntriesActions: React.FC<EntriesActionsProps> = ({ watch, selection, filter, prefix }) => {
    const everywhere = filter.honeytokenId === null;
    const filtered =
        !everywhere ||
        filter.host !== null ||
        filter.target !== null ||
        filter.state !== null ||
        filter.origin !== null;
    return (
        <div className='actions'>
            {everywhere && <NewEntryButton />}
            <ChangeSelectedButton selection={selection} />
            <ExpireSelectedButton
                watch={watch}
                selection={selection}
            />
            {filtered && (
                <ExpireMatchingButton
                    watch={watch}
                    filter={filter}
                    prefix={prefix}
                />
            )}
            {everywhere && <ExpireAllButton />}
            <EntriesCount watch={watch} />
        </div>
    );
};

export default React.memo(EntriesActions);
