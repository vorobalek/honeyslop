import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { invokeHub } from '../../lib/hubConnection';
import { ClientFavoriteChangeType } from '../../types/clientFavoriteChangeType';
import FavoriteStar from '../Common/FavoriteStar';
import React from 'react';

type FavoriteButtonProps = {
    ip: string;
    favorite: boolean;
};

const FavoriteButton: React.FC<FavoriteButtonProps> = ({ ip, favorite }) => {
    const { canOperate } = useSession();
    if (!canOperate) return favorite ? <FavoriteStar /> : null;
    return (
        <button
            type='button'
            className='favorite'
            title={favorite ? 'Remove from favorites' : 'Add to favorites'}
            aria-label='Favorite'
            aria-pressed={favorite}
            onClick={() =>
                perform(async () => {
                    await invokeHub<ClientFavoriteChangeType>('setClientFavorite', ip, !favorite);
                })
            }
        >
            ⭐
        </button>
    );
};

export default React.memo(FavoriteButton);
