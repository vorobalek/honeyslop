import { fieldsLabel, HONEYTOKEN_FIELDS } from '../../lib/honeytokens';
import { HoneytokenFieldType } from '../../types/honeytokenFieldType';
import MultiSelect from '../Common/MultiSelect';
import React from 'react';

type HoneytokenFieldsSelectProps = {
    fields: readonly HoneytokenFieldType[];
    disabled: boolean;
    onChange: (fields: HoneytokenFieldType[]) => void;
};

const HoneytokenFieldsSelect: React.FC<HoneytokenFieldsSelectProps> = ({ fields, disabled, onChange }) => (
    <MultiSelect
        options={HONEYTOKEN_FIELDS}
        chosen={fields}
        label={fieldsLabel(fields)}
        disabled={disabled}
        onChange={(chosen) => onChange(HONEYTOKEN_FIELDS.filter((field) => chosen.includes(field)))}
    />
);

export default React.memo(HoneytokenFieldsSelect);
