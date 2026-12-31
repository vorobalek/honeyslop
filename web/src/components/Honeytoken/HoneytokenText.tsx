import { HoneytokenType } from '../../types/honeytokenType';
import { TextMarkType } from '../../types/textNotesType';
import HoneytokenMark from './HoneytokenMark';
import React, { type ReactNode } from 'react';

type HoneytokenTextProps = {
    text: string;
    marks: readonly TextMarkType[];
    honeytokens: readonly HoneytokenType[];
};

// A text that has honeytokens or may be made into one: HoneytokenSelection offers it for what is selected inside.
const HoneytokenText: React.FC<HoneytokenTextProps> = ({ text, marks, honeytokens }) => {
    const parts: ReactNode[] = [];
    let end = 0;
    for (const mark of marks) {
        parts.push(text.slice(end, mark.from));
        parts.push(
            <HoneytokenMark
                key={mark.from}
                hits={mark.hits}
                honeytokens={honeytokens}
                text={text.slice(mark.from, mark.to)}
            />,
        );
        end = mark.to;
    }
    parts.push(text.slice(end));
    return <span data-honeytoken-source=''>{parts}</span>;
};

export default React.memo(HoneytokenText);
