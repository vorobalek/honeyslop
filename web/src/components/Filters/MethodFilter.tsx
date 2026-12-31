import { LOGGED_METHODS } from '../../lib/constants';
import { methodsLabel, methodsOf, methodsValue } from '../../lib/requests';
import MultiSelect from '../Common/MultiSelect';
import React, { useId, useRef, useState } from 'react';

type MethodFilterProps = {
    method: string;
    onPick: (form: HTMLFormElement) => void;
};

const MethodFilter: React.FC<MethodFilterProps> = ({ method, onPick }) => {
    const id = useId();
    const input = useRef<HTMLInputElement>(null);
    const [chosen, setChosen] = useState<readonly string[]>(() => methodsOf(method));
    const choose = (next: string[]) => {
        setChosen(next);
        // The form is read later, once the input has the new value.
        if (input.current?.form) onPick(input.current.form);
    };
    return (
        <div className='field'>
            <span id={id}>Method</span>
            <input
                ref={input}
                type='hidden'
                name='Method'
                value={methodsValue(chosen)}
            />
            <MultiSelect
                options={LOGGED_METHODS}
                chosen={chosen}
                label={methodsLabel(chosen)}
                labelledBy={id}
                onChange={choose}
            />
        </div>
    );
};

export default React.memo(MethodFilter);
