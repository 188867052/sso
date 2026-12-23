export interface AuthorizeParams {
  clientId: string;
  redirectUri: string;
  state: string;
  next: string;
  confirm: boolean;
}

/** 统一构造 SSO 授权地址，登录页确认流程与管理台直接换票共用。 */
export function buildAuthorizeUrl(params: AuthorizeParams): string {
  const query = new URLSearchParams({
    clientId: params.clientId,
    redirectUri: params.redirectUri,
    state: params.state,
    next: params.next,
    confirm: String(params.confirm)
  });
  return `/auth/authorize?${query.toString()}`;
}
