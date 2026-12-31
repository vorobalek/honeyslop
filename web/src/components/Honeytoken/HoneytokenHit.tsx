import { encodingsLabel } from '../../lib/honeytokens';
import { HoneytokenType } from '../../types/honeytokenType';
import { TextHitType } from '../../types/textNotesType';
import HoneytokenSummary from './HoneytokenSummary';
import React from 'react';

type HoneytokenHitProps = {
    hit: TextHitType;
    honeytoken: HoneytokenType;
};

function around(text: string, value: string): [string, string] {
    const index = text.indexOf(value);
    return index < 0 ? [text, ''] : [text.slice(0, index), text.slice(index + value.length)];
}

const HoneytokenHit: React.FC<HoneytokenHitProps> = ({ hit, honeytoken }) => {
    const [before, after] = around(hit.decoded ?? honeytoken.value, honeytoken.value);
    return (
        <>
            <p className='dialog-title'>Honeytoken</p>
            {hit.encodings.length > 0 && (
                <>
                    <p className='hint'>{`Encoded here: ${encodingsLabel(hit.encodings)}. Decoded:`}</p>
                    <p className='mono decoded-text'>
                        {before}
                        <span className='honeytoken'>{honeytoken.value}</span>
                        {after}
                    </p>
                </>
            )}
            <HoneytokenSummary
                honeytoken={honeytoken}
                withFields
            />
        </>
    );
};

export default React.memo(HoneytokenHit);
