import React from 'react';

const REPOSITORY_URL = 'https://github.com/vorobalek/honeyslop';

type CommitLinkProps = {
    commit: string | null;
    fallback: string;
};

const CommitLink: React.FC<CommitLinkProps> = ({ commit, fallback }) => (
    <a
        className={commit ? 'mono' : undefined}
        href={commit ? `${REPOSITORY_URL}/commit/${commit}` : REPOSITORY_URL}
        title={commit ?? undefined}
        target='_blank'
        rel='noopener'
    >
        {commit ? commit.slice(0, 7) : fallback}
    </a>
);

export default React.memo(CommitLink);
