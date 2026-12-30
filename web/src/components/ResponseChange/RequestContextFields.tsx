import React from 'react';

type RequestContextFieldsProps = {
    active: boolean;
    errors: Record<string, string>;
};

const RequestContextFields: React.FC<RequestContextFieldsProps> = ({ active, errors }) => (
    <fieldset
        hidden={!active}
        disabled={!active}
    >
        <div className='setting'>
            <label htmlFor='change-request-headers'>Request headers</label>
            <textarea
                id='change-request-headers'
                name='RequestHeaders'
                className='mono'
                rows={3}
                spellCheck={false}
                placeholder={'User-Agent: Mozilla/5.0\nAccept: */*'}
            />
            {errors.RequestHeaders && <span className='error'>{errors.RequestHeaders}</span>}
        </div>
        <div className='setting'>
            <label htmlFor='change-request-body'>Request body</label>
            <textarea
                id='change-request-body'
                name='RequestBody'
                className='mono'
                rows={3}
                spellCheck={false}
            />
            {errors.RequestBody && <span className='error'>{errors.RequestBody}</span>}
            <p className='hint'>Optional. Headers and body only tell the model more about the request.</p>
        </div>
    </fieldset>
);

export default React.memo(RequestContextFields);
