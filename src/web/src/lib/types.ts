import type { Lang } from "../i18n";

export interface UserDto {
  id: string;
  userName: string;
  email: string;
  displayName: string;
  pictureUrl: string | null;
  hasPassword: boolean;
  providers: string[];
  isGuest: boolean;
  emailConfirmed: boolean;
  /** IANA name; null until the browser reports it for the first time. */
  timeZoneId: string | null;
  language: Lang;
}

export interface AuthResponse {
  accessToken: string;
  expiresIn: number;
  user: UserDto;
}

export interface ProvidersResponse {
  google: boolean;
  facebook: boolean;
}

export interface MessageResponse {
  message: string;
}
