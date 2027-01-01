import { AUTO_HONEYTOKEN_MAX_LENGTH, HONEYTOKEN_MIN_LENGTH } from '../../lib/constants';
import CheckboxSetting from './CheckboxSetting';
import React, { useState } from 'react';

type AutoHoneytokensSettingProps = {
    enabled: boolean;
    min: number;
    max: number;
    minError: string | undefined;
    maxError: string | undefined;
};

const AutoHoneytokensSetting: React.FC<AutoHoneytokensSettingProps> = ({ enabled, min, max, minError, maxError }) => {
    const [on, setOn] = useState(enabled);
    return (
        <>
            <CheckboxSetting
                name='AutoHoneytokensEnabled'
                label='Auto-Honeytokens: put a new honeytoken into every new response'
                checked={enabled}
                onToggle={setOn}
            >
                The model is told to work a random string into the response. If it does not, the string replaces a
                password, key or token there or goes into a hidden field of the page, and with no place for it the
                response is generated again. The last attempt is served even without one. Off: honeytokens made so far
                are kept and looked for.
            </CheckboxSetting>
            <div
                className='setting'
                hidden={!on && !minError && !maxError}
            >
                <span className='label'>Make honeytokens between, characters</span>
                {/* Read-only ones are sent but not validated: a hidden field that is wrong would block saving. */}
                <div className='duration'>
                    <input
                        type='number'
                        name='AutoHoneytokenMin'
                        aria-label='Shortest honeytoken, characters'
                        min={HONEYTOKEN_MIN_LENGTH}
                        max={AUTO_HONEYTOKEN_MAX_LENGTH}
                        step='1'
                        required
                        readOnly={!on}
                        defaultValue={min}
                    />
                    <input
                        type='number'
                        name='AutoHoneytokenMax'
                        aria-label='Longest honeytoken, characters'
                        min={HONEYTOKEN_MIN_LENGTH}
                        max={AUTO_HONEYTOKEN_MAX_LENGTH}
                        step='1'
                        required
                        readOnly={!on}
                        defaultValue={max}
                    />
                </div>
                {minError && <span className='error'>{minError}</span>}
                {maxError && <span className='error'>{maxError}</span>}
                <p className='hint'>Each one gets a random length in this range. Short ones may turn up by chance.</p>
            </div>
        </>
    );
};

export default React.memo(AutoHoneytokensSetting);
