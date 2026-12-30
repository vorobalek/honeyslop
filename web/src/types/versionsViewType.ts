export type ComponentKindType = 'AdminStatic' | 'Admin' | 'Trap' | 'Worker' | 'Generator' | 'Migrator';

export interface ReplicaType {
    name: string;
    commit: string | null;
    startedAt: string | null;
}

export interface ComponentType {
    kind: ComponentKindType;
    replicas: ReplicaType[];
}

export interface VersionsViewType {
    components: ComponentType[];
}
