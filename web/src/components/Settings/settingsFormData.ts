import { joinDuration } from '../../lib/durations';
import { NoiseTierType } from '../../types/noiseTierType';
import { SettingsFormType } from '../../types/settingsFormType';
import { StaticAnswerType } from '../../types/staticAnswerType';

export const FIELD_OF_ERROR: Record<string, string> = {
    CacheTtl: 'CacheTtl',
    KeepUnused: 'KeepUnused',
    ClaimTimeout: 'ClaimTimeout',
    RetryFailedAfter: 'RetryFailed',
    GenerationTimeLimit: 'TimeLimit',
    GenerationWait: 'GenerationWait',
    RequestRetention: 'RequestRetention',
    UserAgent: 'UserAgent',
    ResponseDelayMilliseconds: 'ResponseDelay',
    AutoDelayMinMilliseconds: 'AutoDelayMin',
    AutoDelayMaxMilliseconds: 'AutoDelayMax',
    AutoHoneytokenMinLength: 'AutoHoneytokenMin',
    AutoHoneytokenMaxLength: 'AutoHoneytokenMax',
    StaticExtensions: 'StaticExtensions',
    StaticPattern: 'StaticPattern',
    StaticAnswer: 'StaticAnswer',
    StaticStatus: 'StaticStatus',
    StaticEntryId: 'StaticEntryId',
    StaticNoise: 'StaticNoise',
};

export function readSettingsForm(form: HTMLFormElement): SettingsFormType {
    const data = new FormData(form);
    const duration = (name: string) => joinDuration(data.get(`${name}Value`), data.get(`${name}Unit`));
    return {
        cacheTtlSeconds: duration('CacheTtl'),
        keepUnusedSeconds: duration('KeepUnused'),
        generationEnabled: data.has('GenerationEnabled'),
        requestRetentionSeconds: duration('RequestRetention'),
        generationWaitSeconds: duration('GenerationWait'),
        allowRefusals: data.has('AllowRefusals'),
        claimTimeoutSeconds: duration('ClaimTimeout'),
        retryFailedSeconds: duration('RetryFailed'),
        generationTimeLimitSeconds: duration('TimeLimit'),
        publicView: data.has('PublicView'),
        userAgent: String(data.get('UserAgent') ?? ''),
        responseDelayMilliseconds: optionalInteger(data.get('ResponseDelay')),
        autoDelayEnabled: data.has('AutoDelayEnabled'),
        autoDelayMinMilliseconds: Number(data.get('AutoDelayMin')),
        autoDelayMaxMilliseconds: Number(data.get('AutoDelayMax')),
        noiseEnabled: data.has('NoiseEnabled'),
        autoHoneytokensEnabled: data.has('AutoHoneytokensEnabled'),
        autoHoneytokenMinLength: Number(data.get('AutoHoneytokenMin')),
        autoHoneytokenMaxLength: Number(data.get('AutoHoneytokenMax')),
        staticExtensions: String(data.get('StaticExtensions') ?? ''),
        staticPattern: String(data.get('StaticPattern') ?? ''),
        staticAnswer: String(data.get('StaticAnswer')) as StaticAnswerType,
        staticStatus: Number(data.get('StaticStatus')),
        staticEntryId: optionalInteger(data.get('StaticEntryId')),
        staticNoise: String(data.get('StaticNoise')) as NoiseTierType,
    };
}

function optionalInteger(value: FormDataEntryValue | null): number | null {
    const text = String(value ?? '').trim();
    return text === '' ? null : Number(text);
}
