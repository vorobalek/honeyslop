import { encodingsLabel } from '../../lib/honeytokens';
import { HoneytokenType } from '../../types/honeytokenType';
import { DecodedTextType } from '../../types/textNotesType';
import HoneytokenText from './HoneytokenText';
import React from 'react';

type DecodedTextsProps = {
    texts: readonly DecodedTextType[];
    honeytokens: readonly HoneytokenType[];
};

const DecodedTexts: React.FC<DecodedTextsProps> = ({ texts, honeytokens }) =>
    texts.map(({ encodings, text, marks }) => (
        <div
            key={text}
            className='decoded'
        >
            <span className='hint'>{`Decoded from ${encodingsLabel(encodings)}`}</span>
            <div className='mono'>
                <HoneytokenText
                    text={text}
                    marks={marks}
                    honeytokens={honeytokens}
                />
            </div>
        </div>
    ));

export default React.memo(DecodedTexts);
