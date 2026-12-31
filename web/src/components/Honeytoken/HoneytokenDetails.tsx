import { useTitle } from '../../hooks/useTitle';
import { useWatched } from '../../hooks/useWatched';
import { deleteHoneytokens } from '../../lib/honeytokens';
import { Watch } from '../../lib/watchStore';
import { HoneytokenType } from '../../types/honeytokenType';
import DeleteButton from '../Common/DeleteButton';
import HoneytokenFields from './HoneytokenFields';
import HoneytokenSummary from './HoneytokenSummary';
import React from 'react';

type HoneytokenDetailsProps = {
    watch: Watch<HoneytokenType>;
};

const HoneytokenDetails: React.FC<HoneytokenDetailsProps> = ({ watch }) => {
    const honeytoken = useWatched(watch, (view) => view);
    useTitle(honeytoken.value);
    return (
        <>
            <pre className='code honeytoken-value'>{honeytoken.value}</pre>
            <div className='actions'>
                <DeleteButton
                    id={honeytoken.id}
                    kind='honeytokens'
                    remove={deleteHoneytokens}
                    listPath='/tokens'
                />
            </div>
            <HoneytokenSummary
                honeytoken={honeytoken}
                withFields={false}
            />
            <div className='actions'>
                <span>Looked for in</span>
                <HoneytokenFields
                    id={honeytoken.id}
                    fields={honeytoken.fields}
                />
            </div>
        </>
    );
};

export default React.memo(HoneytokenDetails);
