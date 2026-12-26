/** 管理台与全局登出页共用的接入系统信息。 */
export interface Target {
  clientId: string;
  displayName: string;
  redirectUri: string;
  homeUrl: string;
  /** 可选的短图标文案（如 AP / QH）；未提供时按 clientId 或名称自动推导。 */
  icon?: string | null;
}

export interface Session {
  authenticated: boolean;
  email: string | null;
  displayName: string | null;
}
