import { HoneyslopSettingsType } from './honeyslopSettingsType';

export interface SettingsViewType {
    settings: HoneyslopSettingsType;
    defaultUserAgent: string;
    defaultResponseDelayMilliseconds: number;
    defaultStaticExtensions: string;
    defaultStaticPattern: string | null;
    defaultSenderName: string | null;
    personalSenderName: string | null;
}
