import { useWatched } from '../../hooks/useWatched';
import { clock } from '../../lib/time';
import { Watch } from '../../lib/watchStore';
import { HoneytokensViewType } from '../../types/honeytokensViewType';
import React from 'react';

type HoneytokensCountProps = {
    watch: Watch<HoneytokensViewType>;
};

const HoneytokensCount: React.FC<HoneytokensCountProps> = ({ watch }) => {
    const total = useWatched(watch, (view) => view.honeytokens.total);
    const asOf = useWatched(watch, (view) => view.asOf);
    return <span className='count'>{`${total} honeytokens · live, updated ${clock(asOf)} UTC`}</span>;
};

export default React.memo(HoneytokensCount);
