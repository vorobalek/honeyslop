import { useSession } from '../../hooks/useSession';
import { perform } from '../../lib/actions';
import { fieldsLabel, saveHoneytokenFields } from '../../lib/honeytokens';
import { postNotice } from '../../lib/noticeStore';
import { HoneytokenFieldType } from '../../types/honeytokenFieldType';
import HoneytokenFieldsSelect from './HoneytokenFieldsSelect';
import React, { useState } from 'react';

type HoneytokenFieldsProps = {
    id: number;
    fields: HoneytokenFieldType[];
};

const HoneytokenFields: React.FC<HoneytokenFieldsProps> = ({ id, fields }) => {
    const { canOperate } = useSession();
    const [chosen, setChosen] = useState<HoneytokenFieldType[] | null>(null);
    const [saving, setSaving] = useState(false);
    if (!canOperate) return fieldsLabel(fields);
    const save = async (next: HoneytokenFieldType[]) => {
        setSaving(true);
        try {
            const change = await saveHoneytokenFields(id, next);
            postNotice(change.done ? `Looked for in: ${fieldsLabel(next)}.` : Object.values(change.errors)[0]);
            if (change.done) setChosen(null);
        } finally {
            setSaving(false);
        }
    };
    const changed = chosen !== null && chosen.join() !== fields.join();
    return (
        <span className='honeytoken-fields'>
            <HoneytokenFieldsSelect
                fields={chosen ?? fields}
                disabled={saving}
                onChange={setChosen}
            />
            {changed && (
                <>
                    <button
                        type='button'
                        disabled={saving || chosen.length === 0}
                        onClick={() => perform(() => save(chosen))}
                    >
                        Save
                    </button>
                    <button
                        type='button'
                        disabled={saving}
                        onClick={() => setChosen(null)}
                    >
                        Cancel
                    </button>
                </>
            )}
        </span>
    );
};

export default React.memo(HoneytokenFields);
