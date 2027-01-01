import { EntryOriginType } from '../types/entryOriginType';
import { EntryStateType } from '../types/entryStateType';
import { RequestOutcomeType } from '../types/requestOutcomeType';
import { ENTRY_ORIGIN_LABELS, ENTRY_ORIGINS, ENTRY_STATES, LOGGED_METHODS, REQUEST_OUTCOMES } from './constants';
import { textParam } from './listQuery';

// A filter of several values, which the query keeps with commas between them.
export type FilterChoice<T extends string = string> = {
    name: string;
    title: string;
    several: string;
    options: readonly T[];
    labelOf: (option: T) => string;
    allIsAny: boolean;
};

const NAMED_OPTIONS = 2;

// All of them is no filter: scanners also send methods that are not on the list.
export const METHOD_CHOICE: FilterChoice = {
    name: 'Method',
    title: 'Method',
    several: 'methods',
    options: LOGGED_METHODS,
    labelOf: (method) => method,
    allIsAny: true,
};

export const OUTCOME_CHOICE: FilterChoice<RequestOutcomeType> = {
    name: 'Outcome',
    title: 'Outcome',
    several: 'outcomes',
    options: REQUEST_OUTCOMES,
    labelOf: (outcome) => outcome.toLowerCase(),
    allIsAny: true,
};

// Without a state the expired entries are left out, so all of them is not the same as none.
export const STATE_CHOICE: FilterChoice<EntryStateType> = {
    name: 'State',
    title: 'State',
    several: 'states',
    options: ENTRY_STATES,
    labelOf: (state) => state.toLowerCase(),
    allIsAny: false,
};

export const ORIGIN_CHOICE: FilterChoice<EntryOriginType> = {
    name: 'Origin',
    title: 'Written',
    several: 'ways',
    options: ENTRY_ORIGINS,
    labelOf: (origin) => ENTRY_ORIGIN_LABELS[origin],
    allIsAny: true,
};

export function chosenOf<T extends string>({ options }: FilterChoice<T>, value: string): T[] {
    const asked = value.toUpperCase().split(',');
    return options.filter((option) => asked.includes(option.toUpperCase()));
}

export function choiceValue<T extends string>({ options, allIsAny }: FilterChoice<T>, chosen: readonly T[]): string {
    return allIsAny && chosen.length === options.length ? '' : chosen.join(',');
}

export function choiceLabel<T extends string>(choice: FilterChoice<T>, chosen: readonly T[]): string {
    if (choiceValue(choice, chosen) === '') return 'any';
    return chosen.length <= NAMED_OPTIONS
        ? chosen.map(choice.labelOf).join(', ')
        : `${chosen.length} ${choice.several}`;
}

export function choiceParam<T extends string>(query: URLSearchParams, choice: FilterChoice<T>): string {
    return choiceValue(choice, chosenOf(choice, textParam(query, choice.name)));
}
