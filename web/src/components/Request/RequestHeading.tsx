import { outcomeBadge } from '../../lib/badges';
import { HoneytokenMatchType } from '../../types/honeytokenMatchType';
import { HoneytokenType } from '../../types/honeytokenType';
import { RequestRecordType } from '../../types/requestRecordType';
import { TextMarkType } from '../../types/textNotesType';
import HoneytokenSign from '../Honeytoken/HoneytokenSign';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import React from 'react';

type RequestHeadingProps = {
    record: RequestRecordType;
    host: readonly TextMarkType[];
    target: readonly TextMarkType[];
    found: readonly HoneytokenMatchType[];
    honeytokens: readonly HoneytokenType[];
};

const RequestHeading: React.FC<RequestHeadingProps> = ({ record, host, target, found, honeytokens }) => (
    <h1 className='request-line'>
        <span className={outcomeBadge(record.outcome)}>{record.outcome.toLowerCase()}</span>
        <span className='mono'>{record.method}</span>
        <span className='mono host'>
            <HoneytokenText
                text={record.host}
                marks={host}
                honeytokens={honeytokens}
            />
        </span>
        <span className='mono target'>
            <HoneytokenText
                text={record.target}
                marks={target}
                honeytokens={honeytokens}
            />
            {found.length > 0 && (
                <HoneytokenSign
                    honeytokens={found.map(({ honeytoken, found }) => ({
                        id: honeytoken.id,
                        value: honeytoken.value,
                        found,
                    }))}
                />
            )}
        </span>
    </h1>
);

export default React.memo(RequestHeading);
