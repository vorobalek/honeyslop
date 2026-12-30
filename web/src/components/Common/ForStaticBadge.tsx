import React from 'react';

const ForStaticBadge: React.FC = () => (
    <span
        className='badge badge-static'
        title='Answers static files when chosen in the settings, never a request of its own'
    >
        for static files
    </span>
);

export default React.memo(ForStaticBadge);
