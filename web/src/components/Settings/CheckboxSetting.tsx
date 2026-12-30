import React, { type ReactNode } from 'react';

type CheckboxSettingProps = {
    name: string;
    label: string;
    checked: boolean;
    onToggle?: (checked: boolean) => void;
    children: ReactNode;
};

const CheckboxSetting: React.FC<CheckboxSettingProps> = ({ name, label, checked, onToggle, children }) => (
    <div className='setting'>
        <label className='checkbox'>
            <input
                type='checkbox'
                id={name}
                name={name}
                defaultChecked={checked}
                onChange={onToggle && ((event) => onToggle(event.currentTarget.checked))}
            />
            {` ${label}`}
        </label>
        <p className='hint'>{children}</p>
    </div>
);

export default React.memo(CheckboxSetting);
