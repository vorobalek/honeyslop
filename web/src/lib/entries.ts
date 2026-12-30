type RequestLine = { id: number; method: string | null; host: string | null; target: string | null };

export function hasRequest(entry: RequestLine): boolean {
    return entry.target !== null;
}

export function pathOrId(entry: RequestLine): string {
    return entry.target ?? `Entry ${entry.id}`;
}

export function requestLine(entry: RequestLine): string {
    return hasRequest(entry) ? `${entry.method} ${entry.host}${entry.target}` : `Entry ${entry.id}`;
}
