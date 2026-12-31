import { useTitle } from '../../hooks/useTitle';
import { useWatched } from '../../hooks/useWatched';
import { Watch } from '../../lib/watchStore';
import { HoneytokenType } from '../../types/honeytokenType';
import DeleteHoneytokenButton from './DeleteHoneytokenButton';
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
                <DeleteHoneytokenButton id={honeytoken.id} />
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
