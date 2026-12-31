import { useSelectionSize } from '../../hooks/useSelection';
import { SelectionStore } from '../../lib/selectionStore';
import React, { useMemo } from 'react';

type SelectAllCheckboxProps = {
    ids: string;
    selection: SelectionStore;
    disabled: boolean;
};

// Takes the ids joined by commas: a list would be a new one with every update.
const SelectAllCheckbox: React.FC<SelectAllCheckboxProps> = ({ ids: joined, selection, disabled }) => {
    const ids = useMemo(() => (joined === '' ? [] : joined.split(',').map(Number)), [joined]);
    const selected = useSelectionSize(selection);
    const all = ids.length > 0 && selected === ids.length && ids.every((id) => selection.has(id));
    return (
        <input
            type='checkbox'
            aria-label='Select all'
            disabled={disabled}
            checked={all}
            onChange={(event) => selection.replace(event.target.checked ? ids : [])}
        />
    );
};

export default React.memo(SelectAllCheckbox);
