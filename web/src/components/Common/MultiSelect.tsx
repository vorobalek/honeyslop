import React, { useId } from 'react';

type MultiSelectProps<T extends string> = {
    options: readonly T[];
    chosen: readonly T[];
    labelOf?: (option: T) => string;
    label: string;
    labelledBy?: string;
    disabled?: boolean;
    onChange: (chosen: T[]) => void;
};

function MultiSelect<T extends string>({
    options,
    chosen,
    labelOf = (option) => option,
    label,
    labelledBy,
    disabled = false,
    onChange,
}: MultiSelectProps<T>) {
    const id = useId();
    const toggle = (option: T, checked: boolean) =>
        onChange(options.filter((x) => (x === option ? checked : chosen.includes(x))));
    return (
        <>
            <button
                id={`${id}-button`}
                type='button'
                className='select-button'
                popoverTarget={id}
                disabled={disabled}
                aria-labelledby={labelledBy && `${labelledBy} ${id}-button`}
            >
                {label}
            </button>
            <div
                id={id}
                popover='auto'
                className='select-list'
            >
                {options.map((option) => (
                    <label
                        key={option}
                        className='checkbox'
                    >
                        <input
                            type='checkbox'
                            checked={chosen.includes(option)}
                            onChange={(event) => toggle(option, event.currentTarget.checked)}
                        />
                        {labelOf(option)}
                    </label>
                ))}
                <div className='select-actions'>
                    <button
                        type='button'
                        className='link'
                        onClick={() => onChange([...options])}
                    >
                        Select all
                    </button>
                    <button
                        type='button'
                        className='link'
                        onClick={() => onChange([])}
                    >
                        Clear all
                    </button>
                </div>
            </div>
        </>
    );
}

export default React.memo(MultiSelect) as typeof MultiSelect;
