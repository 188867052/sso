/** 管理台与全局登出页共用的接入系统信息。 */
export interface Target {
  clientId: string;
  displayName: string;
  redirectUri: string;
  homeUrl: string;
}

export interface Session {
  authenticated: boolean;
  email: string | null;
  displayName: string | null;
}
