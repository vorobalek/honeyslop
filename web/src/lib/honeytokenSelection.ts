import { HONEYTOKEN_MAX_LENGTH, HONEYTOKEN_MIN_LENGTH } from './constants';

export type SelectedText = {
    value: string;
    anchor: DOMRect;
};

const SOURCE = '[data-honeytoken-source]';

function sourceOf(node: Node): Element | null {
    return (node instanceof Element ? node : node.parentElement)?.closest(SOURCE) ?? null;
}

// Selecting a whole line or word by clicks often ends in the next element, with nothing of it but blanks.
function sourceOfRange(range: Range): Element | null {
    const shared = sourceOf(range.commonAncestorContainer);
    if (shared !== null) return shared;
    const text = range.toString().trim();
    for (const source of [sourceOf(range.startContainer), sourceOf(range.endContainer)]) {
        if (source === null) continue;
        const inside = document.createRange();
        inside.selectNodeContents(source);
        if (range.compareBoundaryPoints(Range.START_TO_START, inside) > 0)
            inside.setStart(range.startContainer, range.startOffset);
        if (range.compareBoundaryPoints(Range.END_TO_END, inside) < 0)
            inside.setEnd(range.endContainer, range.endOffset);
        if (inside.toString().trim() === text) return source;
    }
    return null;
}

export function selectedText(): SelectedText | null {
    const selection = window.getSelection();
    if (selection === null || selection.isCollapsed || selection.rangeCount === 0) return null;
    const range = selection.getRangeAt(0);
    const value = range.toString().trim();
    if (value.length < HONEYTOKEN_MIN_LENGTH || value.length > HONEYTOKEN_MAX_LENGTH) return null;
    if (sourceOfRange(range) === null) return null;
    const lines = range.getClientRects();
    return lines.length === 0 ? null : { value, anchor: lines[lines.length - 1] };
}
