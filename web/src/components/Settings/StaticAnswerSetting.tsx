import { NOISE_TIERS, noiseLabel, noiseSize } from '../../lib/noise';
import { HoneyslopSettingsType } from '../../types/honeyslopSettingsType';
import { StaticAnswerType } from '../../types/staticAnswerType';
import StaticEntry from './StaticEntry';
import React, { Suspense, useState } from 'react';

type StaticAnswerSettingProps = {
    settings: HoneyslopSettingsType;
    entryId: number | null;
    noiseEnabled: boolean;
    errors: Record<string, string>;
    onChoose: () => void;
    onCreate: () => void;
};

const STATUS_LABEL: Record<StaticAnswerType, string> = {
    Status: 'Status code',
    Entry: 'Status code if the entry no longer exists',
    Noise: 'Status code while noise defence is off',
};

const StaticAnswerSetting: React.FC<StaticAnswerSettingProps> = ({
    settings,
    entryId,
    noiseEnabled,
    errors,
    onChoose,
    onCreate,
}) => {
    const [answer, setAnswer] = useState(settings.staticAnswer);
    return (
        <>
            <div className='setting'>
                <label htmlFor='StaticAnswer'>Answer static files with</label>
                <select
                    id='StaticAnswer'
                    name='StaticAnswer'
                    value={answer}
                    onChange={(event) => setAnswer(event.currentTarget.value as StaticAnswerType)}
                >
                    <option value='Status'>a status code</option>
                    <option value='Entry'>the response of an entry</option>
                    <option
                        value='Noise'
                        disabled={!noiseEnabled && answer !== 'Noise'}
                    >
                        {noiseEnabled ? 'noise' : 'noise (noise defence is off)'}
                    </option>
                </select>
                {errors.StaticAnswer && <span className='error'>{errors.StaticAnswer}</span>}
                <p className='hint'>
                    An entry and noise are held by the same delay as any response. A noise tier set on a client still
                    wins.
                </p>
            </div>
            <div
                className='setting'
                hidden={answer !== 'Entry'}
            >
                <input
                    type='hidden'
                    name='StaticEntryId'
                    value={entryId ?? ''}
                />
                <p className='static-entry'>
                    {entryId === null ? (
                        'No entry chosen yet'
                    ) : (
                        <Suspense fallback={`Entry ${entryId}`}>
                            <StaticEntry id={entryId} />
                        </Suspense>
                    )}
                </p>
                <div className='actions'>
                    <button
                        type='button'
                        onClick={onChoose}
                    >
                        Choose an entry
                    </button>
                    <button
                        type='button'
                        onClick={onCreate}
                    >
                        New entry
                    </button>
                </div>
                {errors.StaticEntryId && <span className='error'>{errors.StaticEntryId}</span>}
                <p className='hint'>
                    Every static file is answered as if the request of this entry had been made, so changing or
                    regenerating the entry changes the answer, and an expired one is generated again. One created here
                    answers static files only and stays until you replace or expire it.
                </p>
            </div>
            <div
                className='setting'
                hidden={answer !== 'Noise'}
            >
                <label htmlFor='StaticNoise'>Noise tier</label>
                <select
                    id='StaticNoise'
                    name='StaticNoise'
                    defaultValue={settings.staticNoise}
                >
                    {NOISE_TIERS.map((tier) => (
                        <option
                            key={tier}
                            value={tier}
                        >
                            {`${noiseLabel(tier)}: ${noiseSize(tier)} of zero bytes`}
                        </option>
                    ))}
                </select>
                {errors.StaticNoise && <span className='error'>{errors.StaticNoise}</span>}
            </div>
            <div className='setting'>
                <label htmlFor='StaticStatus'>{STATUS_LABEL[answer]}</label>
                <input
                    type='number'
                    id='StaticStatus'
                    name='StaticStatus'
                    min='200'
                    max='599'
                    step='1'
                    required
                    defaultValue={settings.staticStatus}
                />
                {errors.StaticStatus && <span className='error'>{errors.StaticStatus}</span>}
                <p className='hint'>From 300 up it comes with a plain nginx page, below that with an empty body.</p>
            </div>
        </>
    );
};

export default React.memo(StaticAnswerSetting);
