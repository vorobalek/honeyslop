import { useSession } from '../../hooks/useSession';
import { useWatched } from '../../hooks/useWatched';
import { directionOf, QueryValues } from '../../lib/listQuery';
import { SelectionStore } from '../../lib/selectionStore';
import { Watch } from '../../lib/watchStore';
import { RequestsViewType } from '../../types/requestsViewType';
import { SortingType } from '../../types/sortingType';
import SelectAllCheckbox from '../Common/SelectAllCheckbox';
import SortHeader from '../Common/SortHeader';
import RequestsTableRow from './RequestsTableRow';
import React from 'react';

type RequestsTableProps = {
    watch: Watch<RequestsViewType>;
    selection: SelectionStore;
    marked: boolean;
    path: string;
    links: QueryValues;
    sorting: SortingType<string> | null;
};

const COLUMNS: ReadonlyArray<[string, string, string?]> = [
    ['Time', 'Time'],
    ['Client', 'Client'],
    ['Method', 'Method'],
    ['Host', 'Host'],
    ['Path', 'Path'],
    ['Outcome', 'Outcome'],
    ['Code', 'Code', 'number'],
    ['Duration', 'ms', 'number'],
    ['UserAgent', 'User-Agent'],
];

const RequestsTable: React.FC<RequestsTableProps> = ({ watch, selection, marked, path, links, sorting }) => {
    const { canOperate } = useSession();
    const items = useWatched(watch, (view) => view.requests.items);
    const countries = useWatched(watch, (view) => view.countries);
    const delays = useWatched(watch, (view) => view.delays);
    const learnedDelays = useWatched(watch, (view) => view.learnedDelays);
    const favorites = useWatched(watch, (view) => view.favorites);
    return (
        <div className='table-scroll'>
            <table className='entries'>
                <thead>
                    <tr>
                        <th className='check'>
                            <SelectAllCheckbox
                                ids={items.map((request) => request.id).join(',')}
                                selection={selection}
                                disabled={!canOperate}
                            />
                        </th>
                        {COLUMNS.map(([column, label, className]) => (
                            <SortHeader
                                key={column}
                                path={path}
                                filter={links}
                                column={column}
                                current={directionOf(sorting, column)}
                                label={label}
                                className={className}
                            />
                        ))}
                    </tr>
                </thead>
                <tbody>
                    {items.map((request) => (
                        <RequestsTableRow
                            key={request.id}
                            request={request}
                            country={countries[request.clientIp]}
                            delay={delays[request.clientIp] ?? learnedDelays[request.clientIp]}
                            learned={
                                delays[request.clientIp] === undefined && learnedDelays[request.clientIp] !== undefined
                            }
                            favorite={favorites.includes(request.clientIp)}
                            marked={marked}
                            selection={selection}
                            canOperate={canOperate}
                        />
                    ))}
                    {items.length === 0 && (
                        <tr>
                            <td
                                colSpan={10}
                                className='empty'
                            >
                                No requests recorded yet.
                            </td>
                        </tr>
                    )}
                </tbody>
            </table>
        </div>
    );
};

export default React.memo(RequestsTable);
