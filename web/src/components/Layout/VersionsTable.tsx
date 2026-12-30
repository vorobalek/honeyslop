import { useWatched } from '../../hooks/useWatched';
import { display } from '../../lib/time';
import { Watch } from '../../lib/watchStore';
import { ComponentKindType, VersionsViewType } from '../../types/versionsViewType';
import CommitLink from '../Common/CommitLink';
import React from 'react';

type VersionsTableProps = {
    watch: Watch<VersionsViewType>;
};

const LABELS: Readonly<Record<ComponentKindType, string>> = {
    AdminStatic: 'Admin static',
    Admin: 'Admin backend',
    Trap: 'Trap',
    Worker: 'Workers',
    Generator: 'Generators',
    Migrator: 'Migrator',
};

const VersionsTable: React.FC<VersionsTableProps> = ({ watch }) => {
    const components = useWatched(watch, (view) => view.components);
    return (
        <div className='table-scroll'>
            <table>
                <thead>
                    <tr>
                        <th>Component</th>
                        <th>Replica</th>
                        <th>Version</th>
                    </tr>
                </thead>
                {components.map(({ kind, replicas }) => (
                    <tbody key={kind}>
                        {replicas.length === 0 && (
                            <tr>
                                <th scope='row'>{LABELS[kind]}</th>
                                <td
                                    className='hint'
                                    colSpan={2}
                                >
                                    {kind === 'Migrator' ? 'no recorded runs' : 'no replicas found'}
                                </td>
                            </tr>
                        )}
                        {replicas.map(({ name, commit, startedAt }, index) => (
                            <tr key={name}>
                                {index === 0 && (
                                    <th
                                        scope='rowgroup'
                                        rowSpan={replicas.length}
                                    >
                                        {LABELS[kind]}
                                    </th>
                                )}
                                <td className='mono'>
                                    {name}
                                    {startedAt && (
                                        <span className='sub'>
                                            {`${kind === 'Migrator' ? 'last run' : 'started'} ${display(startedAt)} UTC`}
                                        </span>
                                    )}
                                </td>
                                <td>
                                    {commit ? (
                                        <CommitLink
                                            commit={commit}
                                            fallback=''
                                        />
                                    ) : (
                                        <span className='hint'>unknown</span>
                                    )}
                                </td>
                            </tr>
                        ))}
                    </tbody>
                ))}
            </table>
        </div>
    );
};

export default React.memo(VersionsTable);
