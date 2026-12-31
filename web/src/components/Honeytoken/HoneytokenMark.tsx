import { useTooltip } from '../../hooks/useTooltip';
import { HoneytokenType } from '../../types/honeytokenType';
import { TextHitType } from '../../types/textNotesType';
import Floating from '../Common/Floating';
import Link from '../Common/Link';
import HoneytokenHit from './HoneytokenHit';
import React from 'react';

type HoneytokenMarkProps = {
    hits: readonly TextHitType[];
    honeytokens: readonly HoneytokenType[];
    text: string;
};

const HoneytokenMark: React.FC<HoneytokenMarkProps> = ({ hits, honeytokens, text }) => {
    const { anchor, handlers } = useTooltip();
    return (
        <>
            <Link
                className='honeytoken'
                to={`/tokens/${hits[0].honeytokenId}`}
                draggable={false}
                {...handlers}
            >
                {text}
            </Link>
            {anchor && (
                <Floating
                    anchor={anchor}
                    className='honeytoken-tooltip'
                    role='tooltip'
                >
                    {hits.map((hit) => {
                        const honeytoken = honeytokens.find(({ id }) => id === hit.honeytokenId);
                        return (
                            honeytoken && (
                                <HoneytokenHit
                                    key={hit.honeytokenId}
                                    hit={hit}
                                    honeytoken={honeytoken}
                                />
                            )
                        );
                    })}
                </Floating>
            )}
        </>
    );
};

export default React.memo(HoneytokenMark);
