import { STATIC_EXTENSIONS_MAX_LENGTH } from '../../lib/constants';
import React from 'react';

type StaticExtensionsSettingProps = {
    extensions: string | null;
    fallback: string;
    error: string | undefined;
};

const StaticExtensionsSetting: React.FC<StaticExtensionsSettingProps> = ({ extensions, fallback, error }) => (
    <div className='setting'>
        <label htmlFor='StaticExtensions'>Extensions of static files</label>
        <textarea
            id='StaticExtensions'
            name='StaticExtensions'
            className='mono'
            rows={8}
            maxLength={STATIC_EXTENSIONS_MAX_LENGTH}
            spellCheck={false}
            placeholder={fallback}
            defaultValue={extensions ?? fallback}
        />
        {error && <span className='error'>{error}</span>}
        <p className='hint'>
            Separated by commas. Static files never get a response of their own from the model. Empty goes back to the
            default: the STATIC_EXTENSIONS variable, or the built-in list.
        </p>
    </div>
);

export default React.memo(StaticExtensionsSetting);
