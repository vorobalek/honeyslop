import { NoiseTierType } from './noiseTierType';
import { ResponseHeaderType } from './responseHeaderType';

export interface SentResponseType {
    status: number;
    headers: ResponseHeaderType[];
    body: string | null;
    noise: NoiseTierType | null;
}
