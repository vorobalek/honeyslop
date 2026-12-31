import { perform } from '../../lib/actions';
import { HONEYTOKEN_MAX_LENGTH, HONEYTOKEN_MIN_LENGTH } from '../../lib/constants';
import { createHoneytoken, HONEYTOKEN_FIELDS } from '../../lib/honeytokens';
import { HoneytokenFieldType } from '../../types/honeytokenFieldType';
import HoneytokenFieldsSelect from './HoneytokenFieldsSelect';
import React, { useEffect, useRef, useState, type FormEvent } from 'react';

type HoneytokenDialogProps = {
    value: string;
    onCreated: (id: number) => void;
    onClose: () => void;
};

const HoneytokenDialog: React.FC<HoneytokenDialogProps> = ({ value, onCreated, onClose }) => {
    const dialog = useRef<HTMLDialogElement>(null);
    const [fields, setFields] = useState<HoneytokenFieldType[]>([...HONEYTOKEN_FIELDS]);
    const [error, setError] = useState<string | null>(null);
    const [sending, setSending] = useState(false);

    useEffect(() => {
        if (dialog.current?.open === false) dialog.current.showModal();
    }, []);

    const create = async (form: HTMLFormElement) => {
        setSending(true);
        try {
            const change = await createHoneytoken(String(new FormData(form).get('Value') ?? ''), fields);
            if (!change.done) {
                setError(Object.values(change.errors)[0]);
                return;
            }
            dialog.current?.close();
            onCreated(change.ids[0]);
        } finally {
            setSending(false);
        }
    };
    const submit = (event: FormEvent<HTMLFormElement>) => {
        event.preventDefault();
        const form = event.currentTarget;
        perform(() => create(form), setError);
    };

    return (
        <dialog
            className='honeytoken-dialog'
            ref={dialog}
            onClose={onClose}
        >
            <form onSubmit={submit}>
                <p className='dialog-title'>New honeytoken</p>
                <div className='setting'>
                    <label htmlFor='honeytoken-value'>Text to look for</label>
                    <textarea
                        id='honeytoken-value'
                        name='Value'
                        className='mono'
                        rows={3}
                        spellCheck={false}
                        required
                        minLength={HONEYTOKEN_MIN_LENGTH}
                        maxLength={HONEYTOKEN_MAX_LENGTH}
                        defaultValue={value}
                    />
                    <p className='hint'>
                        Exactly as written, letter case included, also when it is encoded or escaped.
                    </p>
                </div>
                <div className='setting'>
                    <span className='label'>Look for it in</span>
                    <HoneytokenFieldsSelect
                        fields={fields}
                        disabled={sending}
                        onChange={setFields}
                    />
                </div>
                {error && <span className='error'>{error}</span>}
                <div className='actions'>
                    <button
                        type='button'
                        onClick={() => dialog.current?.close()}
                    >
                        Cancel
                    </button>
                    <button
                        type='submit'
                        disabled={sending || fields.length === 0}
                    >
                        Create
                    </button>
                </div>
            </form>
        </dialog>
    );
};

export default React.memo(HoneytokenDialog);
