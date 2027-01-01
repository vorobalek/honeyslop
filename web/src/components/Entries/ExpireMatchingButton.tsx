import { useSession } from '../../hooks/useSession';
import { useWatched } from '../../hooks/useWatched';
import { perform } from '../../lib/actions';
import { confirmAction } from '../../lib/confirmation';
import { invokeHub } from '../../lib/hubConnection';
import { firstPageHref } from '../../lib/listQuery';
import { navigate } from '../../lib/navigation';
import { postNotice } from '../../lib/noticeStore';
import { Watch } from '../../lib/watchStore';
import { EntriesViewType } from '../../types/entriesViewType';
import { EntryFilterType } from '../../types/entryFilterType';
import { expiredNotice } from './expiredNotice';
import React, { type FormEvent } from 'react';

type ExpireMatchingButtonProps = {
    watch: Watch<EntriesViewType>;
    filter: EntryFilterType;
    prefix: string;
};

const ExpireMatchingButton: React.FC<ExpireMatchingButtonProps> = ({ watch, filter, prefix }) => {
    const { canOperate } = useSession();
    const total = useWatched(watch, (view) => view.entries.total);
    if (total === 0 || filter.state === 'Expired') return null;
    // The total counts the expired entries the filter also lists, and there is nothing to expire in them.
    const counted = filter.state?.split(',').includes('Expired') ? '' : `${total} `;
    const expire = async (event: FormEvent) => {
        event.preventDefault();
        const which = filter.honeytokenId === null ? 'matching' : 'with this honeytoken that match';
        if (!(await confirmAction({ question: `Expire all ${counted}entries ${which} the filter?` }))) return;
        const count = await invokeHub<number>('expireMatching', filter);
        navigate(firstPageHref(prefix), { replace: true });
        postNotice(expiredNotice(count));
    };
    return (
        <form onSubmit={(event) => perform(() => expire(event))}>
            <button
                type='submit'
                className='danger'
                disabled={!canOperate}
                title={canOperate ? undefined : 'Sign in to expire entries'}
            >
                {`Expire ${counted}matching`}
            </button>
        </form>
    );
};

export default React.memo(ExpireMatchingButton);
