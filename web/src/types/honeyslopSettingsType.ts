import { NoiseTierType } from './noiseTierType';
import { StaticAnswerType } from './staticAnswerType';

export interface HoneyslopSettingsType {
    cacheTtl: string;
    keepUnused: string;
    generationEnabled: boolean;
    requestRetention: string;
    generationWait: string;
    allowRefusals: boolean;
    claimTimeout: string;
    retryFailedAfter: string;
    generationTimeLimit: string;
    publicView: boolean;
    userAgent: string | null;
    responseDelayMilliseconds: number | null;
    autoDelayEnabled: boolean;
    autoDelayMinMilliseconds: number;
    autoDelayMaxMilliseconds: number;
    noiseEnabled: boolean;
    autoHoneytokensEnabled: boolean;
    autoHoneytokenMinLength: number;
    autoHoneytokenMaxLength: number;
    staticExtensions: string | null;
    staticPattern: string | null;
    staticAnswer: StaticAnswerType;
    staticStatus: number;
    staticEntryId: number | null;
    staticNoise: NoiseTierType;
}
