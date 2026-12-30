import { STATIC_PATTERN_MAX_LENGTH } from '../../lib/constants';
import React from 'react';

type StaticPatternSettingProps = {
    pattern: string | null;
    fallback: string | null;
    error: string | undefined;
};

const StaticPatternSetting: React.FC<StaticPatternSettingProps> = ({ pattern, fallback, error }) => (
    <div className='setting'>
        <label htmlFor='StaticPattern'>Regular expression instead of the extensions</label>
        <textarea
            id='StaticPattern'
            name='StaticPattern'
            className='mono'
            rows={2}
            maxLength={STATIC_PATTERN_MAX_LENGTH}
            spellCheck={false}
            placeholder={fallback ?? 'Not set'}
            defaultValue={pattern ?? ''}
        />
        {error && <span className='error'>{error}</span>}
        <p className='hint'>
            For rules a list of extensions cannot express: when set, it alone decides what a static file is. Looks for a
            match anywhere in the decoded path without its query, ignoring case; lookarounds and backreferences are not
            supported. Empty uses the STATIC_PATTERN variable, or the extensions when that is not set.
        </p>
    </div>
);

export default React.memo(StaticPatternSetting);
