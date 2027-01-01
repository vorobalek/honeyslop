import { choiceLabel, choiceValue, chosenOf, FilterChoice } from '../../lib/filterChoices';
import MultiSelect from '../Common/MultiSelect';
import React, { useId, useRef, useState } from 'react';

type ChoiceFilterProps<T extends string> = {
    choice: FilterChoice<T>;
    value: string;
    onPick: (form: HTMLFormElement) => void;
};

function ChoiceFilter<T extends string>({ choice, value, onPick }: ChoiceFilterProps<T>) {
    const id = useId();
    const input = useRef<HTMLInputElement>(null);
    const [chosen, setChosen] = useState<readonly T[]>(() => chosenOf(choice, value));
    const choose = (next: T[]) => {
        setChosen(next);
        // The form is read later, once the input has the new value.
        if (input.current?.form) onPick(input.current.form);
    };
    return (
        <div className='field'>
            <span id={id}>{choice.title}</span>
            <input
                ref={input}
                type='hidden'
                name={choice.name}
                value={choiceValue(choice, chosen)}
            />
            <MultiSelect
                options={choice.options}
                chosen={chosen}
                labelOf={choice.labelOf}
                label={choiceLabel(choice, chosen)}
                labelledBy={id}
                onChange={choose}
            />
        </div>
    );
}

export default React.memo(ChoiceFilter) as typeof ChoiceFilter;
