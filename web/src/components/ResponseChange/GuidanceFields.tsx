import { GUIDANCE_MAX_LENGTH } from '../../lib/constants';
import React from 'react';

type GuidanceFieldsProps = {
    active: boolean;
    forStatic: boolean;
    guidance: string | null;
    error: string | undefined;
};

const GuidanceFields: React.FC<GuidanceFieldsProps> = ({ active, forStatic, guidance, error }) => (
    <fieldset
        role='tabpanel'
        hidden={!active}
        disabled={!active}
    >
        <div className='setting'>
            <label htmlFor='change-guidance'>Comment for the model</label>
            <textarea
                id='change-guidance'
                name='Guidance'
                rows={5}
                required={forStatic}
                maxLength={GUIDANCE_MAX_LENGTH}
                placeholder={
                    forStatic
                        ? 'What every static file should answer, such as an nginx error page'
                        : 'Which software and version to answer as, and what to show'
                }
                defaultValue={guidance ?? ''}
            />
            {error && <span className='error'>{error}</span>}
            <p className='hint'>
                {forStatic
                    ? 'The model writes the response from this alone, it does not see which file is asked for.'
                    : 'Optional. The model gets it along with its usual instructions for this request.'}
            </p>
        </div>
    </fieldset>
);

export default React.memo(GuidanceFields);
