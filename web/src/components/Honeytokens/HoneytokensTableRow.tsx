import { fieldsLabel } from '../../lib/honeytokens';
import { SelectionStore } from '../../lib/selectionStore';
import { display, displayOrDash } from '../../lib/time';
import { HoneytokenType } from '../../types/honeytokenType';
import Link from '../Common/Link';
import RowCheckbox from '../Common/RowCheckbox';
import React from 'react';

type HoneytokensTableRowProps = {
    honeytoken: HoneytokenType;
    selection: SelectionStore;
    canOperate: boolean;
};

const HoneytokensTableRow: React.FC<HoneytokensTableRowProps> = ({ honeytoken, selection, canOperate }) => (
    <tr>
        <td className='check'>
            <RowCheckbox
                id={honeytoken.id}
                label={`Select honeytoken ${honeytoken.id}`}
                selection={selection}
                disabled={!canOperate}
            />
        </td>
        <td className='mono target'>
            <Link
                className='honeytoken-link'
                to={`/tokens/${honeytoken.id}`}
            >
                {honeytoken.value}
            </Link>
        </td>
        <td>{fieldsLabel(honeytoken.fields)}</td>
        <td className='number'>
            {honeytoken.requests}
            {honeytoken.searching && <span className='sub'>searching the past</span>}
        </td>
        <td className='time'>{displayOrDash(honeytoken.lastSeenAt)}</td>
        <td className='time'>{display(honeytoken.createdAt)}</td>
        {canOperate && <td>{honeytoken.createdBy ?? '—'}</td>}
    </tr>
);

export default React.memo(HoneytokensTableRow);
