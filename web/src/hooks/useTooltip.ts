import { useEffect, useState, type SyntheticEvent } from 'react';

// Where the hovered or focused element is, null while a tooltip is not to be shown.
export function useTooltip() {
    const [anchor, setAnchor] = useState<DOMRect | null>(null);
    const open = anchor !== null;
    const show = (event: SyntheticEvent<HTMLElement>) => setAnchor(event.currentTarget.getClientRects()[0]);
    const hide = () => setAnchor(null);
    useEffect(() => {
        if (!open) return;
        window.addEventListener('scroll', hide, true);
        return () => window.removeEventListener('scroll', hide, true);
    }, [open]);
    return { anchor, handlers: { onMouseEnter: show, onMouseLeave: hide, onFocus: show, onBlur: hide } };
}
