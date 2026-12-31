import { HoneytokenType } from '../../types/honeytokenType';
import { ResponseHeaderType } from '../../types/responseHeaderType';
import { ResponseNotesType } from '../../types/textNotesType';
import DecodedTexts from '../Honeytoken/DecodedTexts';
import HoneytokenText from '../Honeytoken/HoneytokenText';
import React from 'react';

type ResponseContentProps = {
    headers: ResponseHeaderType[];
    body: string | null;
    notes: ResponseNotesType;
    honeytokens: readonly HoneytokenType[];
    previewOf: number | null;
};

const ResponseContent: React.FC<ResponseContentProps> = ({ headers, body, notes, honeytokens, previewOf }) => (
    <>
        <h2>Response headers</h2>
        <div className='table-scroll'>
            <table className='headers'>
                <tbody>
                    {headers.map((header, index) => (
                        <tr key={index}>
                            <th className='mono'>{header.name}</th>
                            <td className='mono'>
                                <HoneytokenText
                                    text={header.value}
                                    marks={notes.headers[index].marks}
                                    honeytokens={honeytokens}
                                />
                                <DecodedTexts
                                    texts={notes.headers[index].decoded}
                                    honeytokens={honeytokens}
                                />
                            </td>
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
        {body !== null && (
            <>
                <h2>Response body</h2>
                <pre className='code body'>
                    <HoneytokenText
                        text={body}
                        marks={notes.body.marks}
                        honeytokens={honeytokens}
                    />
                </pre>
                <DecodedTexts
                    texts={notes.body.decoded}
                    honeytokens={honeytokens}
                />
            </>
        )}
        {previewOf !== null && (
            <>
                <h2>Preview</h2>
                <iframe
                    className='preview'
                    sandbox=''
                    title='Rendered response body'
                    src={`/entries/${previewOf}/preview`}
                />
            </>
        )}
    </>
);

export default React.memo(ResponseContent);
