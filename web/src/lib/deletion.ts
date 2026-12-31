// Asks first. Returns what to tell once they are deleted, null when the answer was no.
export type DeleteRecords = (ids: number[]) => Promise<string | null>;
