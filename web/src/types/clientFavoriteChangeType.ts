export interface ClientFavoriteChangeType {
    errors: Record<string, string>;
    favorite: boolean;
    changed: boolean;
}
