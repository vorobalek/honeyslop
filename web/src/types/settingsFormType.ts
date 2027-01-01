import { NoiseTierType } from './noiseTierType';
import { StaticAnswerType } from './staticAnswerType';

export interface SettingsFormType {
    cacheTtlSeconds: number;
    keepUnusedSeconds: number;
    generationEnabled: boolean;
    requestRetentionSeconds: number;
    generationWaitSeconds: number;
    allowRefusals: boolean;
    claimTimeoutSeconds: number;
    retryFailedSeconds: number;
    generationTimeLimitSeconds: number;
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
