import { fieldsLabel, HONEYTOKEN_FIELDS } from '../../lib/honeytokens';
import { HoneytokenFieldType } from '../../types/honeytokenFieldType';
import React, { useId, useRef, type ToggleEvent } from 'react';

type HoneytokenFieldsSelectProps = {
    fields: readonly HoneytokenFieldType[];
    disabled: boolean;
    onChange: (fields: HoneytokenFieldType[]) => void;
};

const LIST_HEIGHT = 240;
const GAP = 4;

const HoneytokenFieldsSelect: React.FC<HoneytokenFieldsSelectProps> = ({ fields, disabled, onChange }) => {
    const id = useId();
    const button = useRef<HTMLButtonElement>(null);
    // The top layer does not know the button: open on the side of it that has the room.
    const place = (event: ToggleEvent<HTMLDivElement>) => {
        const anchor = button.current?.getBoundingClientRect();
        if (event.newState !== 'open' || anchor === undefined) return;
        const { style } = event.currentTarget;
        const below = window.innerHeight - anchor.bottom >= Math.min(LIST_HEIGHT, anchor.top);
        style.left = `${anchor.left}px`;
        style.minWidth = `${anchor.width}px`;
        style.top = below ? `${anchor.bottom + GAP}px` : 'auto';
        style.bottom = below ? 'auto' : `${window.innerHeight - anchor.top + GAP}px`;
    };
    const toggle = (field: HoneytokenFieldType, chosen: boolean) =>
        onChange(HONEYTOKEN_FIELDS.filter((x) => (x === field ? chosen : fields.includes(x))));
    return (
        <>
            <button
                ref={button}
                type='button'
                className='select-button'
                popoverTarget={id}
                disabled={disabled}
            >
                {fieldsLabel(fields)}
            </button>
            <div
                id={id}
                popover='auto'
                className='select-list'
                onBeforeToggle={place}
            >
                {HONEYTOKEN_FIELDS.map((field) => (
                    <label
                        key={field}
                        className='checkbox'
                    >
                        <input
                            type='checkbox'
                            checked={fields.includes(field)}
                            onChange={(event) => toggle(field, event.currentTarget.checked)}
                        />
                        {field}
                    </label>
                ))}
                <div className='select-actions'>
                    <button
                        type='button'
                        className='link'
                        onClick={() => onChange([...HONEYTOKEN_FIELDS])}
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

export default React.memo(HoneytokenFieldsSelect);
