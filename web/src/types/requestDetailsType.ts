import { CountryType } from './countryType';
import { HoneytokenMatchType } from './honeytokenMatchType';
import { HoneytokenType } from './honeytokenType';
import { RequestHeaderType } from './requestHeaderType';
import { RequestRecordType } from './requestRecordType';
import { SentResponseType } from './sentResponseType';
import { ResponseNotesType, TextNotesType } from './textNotesType';

export interface RequestDetailsType {
    request: RequestRecordType;
    country: CountryType | null;
    favorite: boolean;
    response: SentResponseType | null;
    headers: RequestHeaderType[];
    notes: {
        host: TextNotesType;
        target: TextNotesType;
        body: TextNotesType;
        response: ResponseNotesType;
    };
    found: HoneytokenMatchType[];
    honeytokens: HoneytokenType[];
}
