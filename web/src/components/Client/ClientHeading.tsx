import { useWatched } from '../../hooks/useWatched';
import { Watch } from '../../lib/watchStore';
import { ClientType } from '../../types/clientType';
import CountryFlag from '../Common/CountryFlag';
import FavoriteButton from './FavoriteButton';
import React from 'react';

type ClientHeadingProps = {
    watch: Watch<ClientType>;
};

const ClientHeading: React.FC<ClientHeadingProps> = ({ watch }) => {
    const ip = useWatched(watch, (client) => client.ip);
    const country = useWatched(watch, (client) => client.country);
    const favorite = useWatched(watch, (client) => client.favorite);
    return (
        <h1 className='request-line'>
            {country && <CountryFlag country={country} />}
            <span className='mono'>
                {ip}
                <FavoriteButton
                    ip={ip}
                    favorite={favorite}
                />
            </span>
        </h1>
    );
};

export default React.memo(ClientHeading);
