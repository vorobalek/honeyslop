export interface RequestFilterType {
    clientIp: string | null;
    method: string | null;
    host: string | null;
    target: string | null;
    outcome: string | null;
    entryId: number | null;
    honeytokenId: number | null;
}
