import { FILTER_DELAY } from '../../lib/constants';
import StaticEntryChoices from './StaticEntryChoices';
import React, { Suspense, useEffect, useRef, useState, type FormEvent } from 'react';

type StaticEntryDialogProps = {
    onChosen: (id: number) => void;
    onClose: () => void;
};

type Search = { host: string; target: string };

const EVERYTHING: Search = { host: '', target: '' };

const StaticEntryDialog: React.FC<StaticEntryDialogProps> = ({ onChosen, onClose }) => {
    const dialog = useRef<HTMLDialogElement>(null);
    const timer = useRef(0);
    const [search, setSearch] = useState(EVERYTHING);

    useEffect(() => {
        if (dialog.current?.open === false) dialog.current.showModal();
        return () => window.clearTimeout(timer.current);
    }, []);

    const apply = (form: HTMLFormElement) => {
        window.clearTimeout(timer.current);
        const data = new FormData(form);
        setSearch({ host: String(data.get('Host')).trim(), target: String(data.get('Target')).trim() });
    };
    const onInput = (event: FormEvent<HTMLFormElement>) => {
        const form = event.currentTarget;
        window.clearTimeout(timer.current);
        timer.current = window.setTimeout(() => apply(form), FILTER_DELAY);
    };
    const choose = (id: number) => {
        onChosen(id);
        dialog.current?.close();
    };

    return (
        <dialog
            className='choose-entry'
            ref={dialog}
            onClose={onClose}
        >
            <p className='dialog-title'>Choose an entry for static files</p>
            <form
                className='filters'
                onInput={onInput}
                onSubmit={(event) => {
                    event.preventDefault();
                    apply(event.currentTarget);
                }}
            >
                <label>
                    Host
                    <input
                        type='search'
                        name='Host'
                        placeholder='contains'
                    />
                </label>
                <label>
                    Path
                    <input
                        type='search'
                        name='Target'
                        placeholder='contains'
                    />
                </label>
            </form>
            <Suspense fallback={<p className='hint'>Loading…</p>}>
                <StaticEntryChoices
                    key={`${search.host}\n${search.target}`}
                    host={search.host}
                    target={search.target}
                    onChoose={choose}
                />
            </Suspense>
            <div className='actions'>
                <button
                    type='button'
                    onClick={() => dialog.current?.close()}
                >
                    Cancel
                </button>
            </div>
        </dialog>
    );
};

export default React.memo(StaticEntryDialog);
