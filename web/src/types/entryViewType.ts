import { CountryType } from './countryType';
import { EntryStateType } from './entryStateType';
import { EntryType } from './entryType';
import { GenerationOutputType } from './generationOutputType';
import { HoneytokenType } from './honeytokenType';
import { ResponseNotesType, TextNotesType } from './textNotesType';

export interface EntryViewType {
    entry: EntryType;
    state: EntryStateType;
    canPreview: boolean;
    country: CountryType | null;
    favorite: boolean;
    currentId: number | null;
    output: GenerationOutputType | null;
    defaultResponseDelayMilliseconds: number;
    noiseEnabled: boolean;
    canAddHoneytoken: boolean;
    notes: {
        host: TextNotesType;
        target: TextNotesType;
        requestHeaders: TextNotesType;
        requestBody: TextNotesType;
        response: ResponseNotesType;
    };
    honeytokens: HoneytokenType[];
    asOf: string;
}
