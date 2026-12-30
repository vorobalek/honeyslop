import React from 'react';

const FavoriteStar: React.FC = () => (
    <span
        className='favorite'
        role='img'
        title='Favorite'
        aria-label='Favorite'
    >
        ⭐
    </span>
);

export default React.memo(FavoriteStar);
