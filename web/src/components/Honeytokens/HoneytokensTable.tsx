import { useSession } from '../../hooks/useSession';
import { useWatched } from '../../hooks/useWatched';
import { directionOf, QueryValues } from '../../lib/listQuery';
import { SelectionStore } from '../../lib/selectionStore';
import { Watch } from '../../lib/watchStore';
import { HoneytokensViewType } from '../../types/honeytokensViewType';
import { SortingType } from '../../types/sortingType';
import SelectAllCheckbox from '../Common/SelectAllCheckbox';
import SortHeader from '../Common/SortHeader';
import HoneytokensTableRow from './HoneytokensTableRow';
import React from 'react';

type HoneytokensTableProps = {
    watch: Watch<HoneytokensViewType>;
    selection: SelectionStore;
    links: QueryValues;
    sorting: SortingType<string> | null;
};

const HoneytokensTable: React.FC<HoneytokensTableProps> = ({ watch, selection, links, sorting }) => {
    const { canOperate } = useSession();
    const items = useWatched(watch, (view) => view.honeytokens.items);
    const header = (column: string, label: string, className?: string) => (
        <SortHeader
            path='/tokens'
            filter={links}
            column={column}
            current={directionOf(sorting, column)}
            label={label}
            className={className}
        />
    );
    return (
        <div className='table-scroll'>
            <table className='entries'>
                <thead>
                    <tr>
                        <th className='check'>
                            <SelectAllCheckbox
                                ids={items.map((honeytoken) => honeytoken.id).join(',')}
                                selection={selection}
                                disabled={!canOperate}
                            />
                        </th>
                        {header('Value', 'Honeytoken')}
                        <th>Looked for in</th>
                        {header('Requests', 'Requests', 'number')}
                        {header('LastSeen', 'Last seen')}
                        {header('Created', 'Created')}
                        {canOperate && header('By', 'By')}
                    </tr>
                </thead>
                <tbody>
                    {items.map((honeytoken) => (
                        <HoneytokensTableRow
                            key={honeytoken.id}
                            honeytoken={honeytoken}
                            selection={selection}
                            canOperate={canOperate}
                        />
                    ))}
                    {items.length === 0 && (
                        <tr>
                            <td
                                colSpan={canOperate ? 7 : 6}
                                className='empty'
                            >
                                No honeytokens. Create one here, or select text on the page of an entry or a request.
                            </td>
                        </tr>
                    )}
                </tbody>
            </table>
        </div>
    );
};

export default React.memo(HoneytokensTable);
