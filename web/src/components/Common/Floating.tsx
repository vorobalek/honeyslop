import React, { useLayoutEffect, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';

type FloatingProps = {
    anchor: DOMRect;
    className: string;
    role?: string;
    children: ReactNode;
};

const MARGIN = 8;

// Below what it is about, above it when there is no room.
const Floating: React.FC<FloatingProps> = ({ anchor, className, role, children }) => {
    const box = useRef<HTMLDivElement>(null);
    useLayoutEffect(() => {
        const element = box.current;
        if (element === null) return;
        const { width, height } = element.getBoundingClientRect();
        const below = anchor.bottom + MARGIN;
        const fits = below + height + MARGIN <= window.innerHeight || anchor.top < height + 2 * MARGIN;
        element.style.top = `${fits ? below : anchor.top - height - MARGIN}px`;
        element.style.left = `${Math.max(MARGIN, Math.min(anchor.left, window.innerWidth - width - MARGIN))}px`;
    }, [anchor, children]);
    return createPortal(
        <div
            ref={box}
            className={`floating ${className}`}
            role={role}
        >
            {children}
        </div>,
        document.body,
    );
};

export default React.memo(Floating);
