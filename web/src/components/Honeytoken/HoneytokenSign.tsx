import { useTooltip } from '../../hooks/useTooltip';
import { HoneytokenFieldType } from '../../types/honeytokenFieldType';
import Floating from '../Common/Floating';
import React from 'react';

type HoneytokenSignProps = {
    honeytokens: readonly { id: number; value: string; found: HoneytokenFieldType[] }[];
};

const HoneytokenSign: React.FC<HoneytokenSignProps> = ({ honeytokens }) => {
    const { anchor, handlers } = useTooltip();
    return (
        <>
            <span
                className='honeytoken-sign'
                role='img'
                aria-label='Has honeytokens'
                tabIndex={0}
                {...handlers}
            >
                ⚠️
            </span>
            {anchor && (
                <Floating
                    anchor={anchor}
                    className='honeytoken-tooltip'
                    role='tooltip'
                >
                    <p className='dialog-title'>{honeytokens.length === 1 ? 'Honeytoken' : 'Honeytokens'}</p>
                    {honeytokens.map(({ id, value, found }) => (
                        <div
                            key={id}
                            className='honeytoken-found'
                        >
                            <span className='mono honeytoken-link'>{value}</span>
                            <span className='hint'>{`in ${found.join(', ')}`}</span>
                        </div>
                    ))}
                </Floating>
            )}
        </>
    );
};

export default React.memo(HoneytokenSign);
