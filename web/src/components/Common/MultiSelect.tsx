import React, { useId } from 'react';

type MultiSelectProps = {
    options: readonly string[];
    chosen: readonly string[];
    label: string;
    labelledBy?: string;
    disabled?: boolean;
    onChange: (chosen: string[]) => void;
};

const MultiSelect: React.FC<MultiSelectProps> = ({
    options,
    chosen,
    label,
    labelledBy,
    disabled = false,
    onChange,
}) => {
    const id = useId();
    const toggle = (option: string, checked: boolean) =>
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
                        {option}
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
};

export default React.memo(MultiSelect);
