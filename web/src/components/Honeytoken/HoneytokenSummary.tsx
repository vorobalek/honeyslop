import { useSession } from '../../hooks/useSession';
import { fieldsLabel } from '../../lib/honeytokens';
import { display, displayOrDash } from '../../lib/time';
import { HoneytokenType } from '../../types/honeytokenType';
import React from 'react';

type HoneytokenSummaryProps = {
    honeytoken: HoneytokenType;
    withFields: boolean;
};

const HoneytokenSummary: React.FC<HoneytokenSummaryProps> = ({ honeytoken, withFields }) => {
    const { canOperate } = useSession();
    return (
        <dl className='meta'>
            <dt>Created</dt>
            <dd>{`${display(honeytoken.createdAt)} UTC`}</dd>
            {canOperate && (
                <>
                    <dt>By</dt>
                    <dd>{honeytoken.createdBy ?? '—'}</dd>
                </>
            )}
            {withFields && (
                <>
                    <dt>Looked for in</dt>
                    <dd>{fieldsLabel(honeytoken.fields)}</dd>
                </>
            )}
            <dt>Requests</dt>
            <dd>{`${honeytoken.requests}${honeytoken.searching ? ', still searching the past ones' : ''}`}</dd>
            <dt>Last seen</dt>
            <dd>{honeytoken.lastSeenAt ? `${displayOrDash(honeytoken.lastSeenAt)} UTC` : 'never'}</dd>
        </dl>
    );
};

export default React.memo(HoneytokenSummary);
