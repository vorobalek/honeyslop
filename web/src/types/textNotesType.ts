import { TextEncodingType } from './textEncodingType';

export interface TextHitType {
    honeytokenId: number;
    encodings: TextEncodingType[];
    decoded: string | null;
}

export interface TextMarkType {
    from: number;
    to: number;
    hits: TextHitType[];
}

export interface DecodedTextType {
    encodings: TextEncodingType[];
    text: string;
    marks: TextMarkType[];
}

export interface TextNotesType {
    marks: TextMarkType[];
    decoded: DecodedTextType[];
}

export interface ResponseNotesType {
    headers: TextNotesType[];
    body: TextNotesType;
}
