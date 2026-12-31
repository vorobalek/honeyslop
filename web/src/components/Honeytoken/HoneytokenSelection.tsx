import { useSession } from '../../hooks/useSession';
import { selectedText, SelectedText } from '../../lib/honeytokenSelection';
import { postNotice } from '../../lib/noticeStore';
import { HoneytokenType } from '../../types/honeytokenType';
import Floating from '../Common/Floating';
import HoneytokenDialog from './HoneytokenDialog';
import React, { useEffect, useState } from 'react';

type HoneytokenSelectionProps = {
    honeytokens: readonly HoneytokenType[];
};

function clearSelection(): void {
    window.getSelection()?.removeAllRanges();
    postNotice('The honeytoken is created. The requests logged before it are being searched.');
}

const HoneytokenSelection: React.FC<HoneytokenSelectionProps> = ({ honeytokens }) => {
    const { canOperate } = useSession();
    const [selected, setSelected] = useState<SelectedText | null>(null);
    const [creating, setCreating] = useState<string | null>(null);

    useEffect(() => {
        if (!canOperate) return;
        let pressed = false;
        const offer = () => setSelected(selectedText());
        const onPress = () => (pressed = true);
        const onRelease = () => {
            pressed = false;
            // The selection is updated only after the click that clears it.
            window.requestAnimationFrame(offer);
        };
        const onSelection = () => {
            if (!pressed) offer();
        };
        const onScroll = () => setSelected(null);
        document.addEventListener('pointerdown', onPress);
        document.addEventListener('pointerup', onRelease);
        document.addEventListener('pointercancel', onRelease);
        document.addEventListener('selectionchange', onSelection);
        window.addEventListener('scroll', onScroll, true);
        return () => {
            document.removeEventListener('pointerdown', onPress);
            document.removeEventListener('pointerup', onRelease);
            document.removeEventListener('pointercancel', onRelease);
            document.removeEventListener('selectionchange', onSelection);
            window.removeEventListener('scroll', onScroll, true);
        };
    }, [canOperate]);

    const known = selected !== null && honeytokens.some((honeytoken) => honeytoken.value === selected.value);
    return (
        <>
            {selected !== null && !known && creating === null && (
                <Floating
                    anchor={selected.anchor}
                    className='honeytoken-offer'
                >
                    <button
                        type='button'
                        onPointerDown={(event) => event.preventDefault()}
                        onMouseDown={(event) => event.preventDefault()}
                        onClick={() => setCreating(selected.value)}
                    >
                        Create honeytoken
                    </button>
                </Floating>
            )}
            {creating !== null && (
                <HoneytokenDialog
                    value={creating}
                    onCreated={clearSelection}
                    onClose={() => setCreating(null)}
                />
            )}
        </>
    );
};

export default React.memo(HoneytokenSelection);
