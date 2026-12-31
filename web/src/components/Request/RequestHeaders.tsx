import { useSession } from '../../hooks/useSession';
import { HoneytokenType } from '../../types/honeytokenType';
import { RequestHeaderType } from '../../types/requestHeaderType';
import DecodedTexts from '../Honeytoken/DecodedTexts';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import React from 'react';

type RequestHeadersProps = {
    headers: readonly RequestHeaderType[];
    honeytokens: readonly HoneytokenType[];
};

const RequestHeaders: React.FC<RequestHeadersProps> = ({ headers, honeytokens }) => {
    const { canOperate } = useSession();
    if (headers.length === 0) return null;
    return (
        <>
            <h2>Request headers</h2>
            <div className='table-scroll'>
                <table className='headers'>
                    <tbody>
                        {headers.map(({ name, value, hidden, notes }, index) => (
                            <tr key={index}>
                                <th className='mono'>{name}</th>
                                <td className='mono'>
                                    <HoneytokenText
                                        text={value}
                                        marks={notes.marks}
                                        honeytokens={honeytokens}
                                    />
                                    {hidden && (
                                        <span className='sub'>
                                            {canOperate ? 'The values were not kept' : 'Sign in to see the values'}
                                        </span>
                                    )}
                                    <DecodedTexts
                                        texts={notes.decoded}
                                        honeytokens={honeytokens}
                                    />
                                </td>
                            </tr>
                        ))}
                    </tbody>
                </table>
            </div>
        </>
    );
};

export default React.memo(RequestHeaders);
