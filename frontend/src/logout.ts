import type { Target } from "./types";

/** SSO-21: 全局登出相关的纯函数与通知逻辑，供退出页及其他清态流程复用。 */

/** 只接受本 SSO 已登记系统的地址，或站内相对路径，避免退出页被当成开放重定向。 */
export function safeReturnUrl(raw: string | null, targets: Target[]): string {
  if (!raw) return "/login";
  if (raw.startsWith("/") && !raw.startsWith("//")) return raw;
  try {
    const url = new URL(raw);
    if (targets.some((target) => {
      try { return new URL(target.homeUrl).origin === url.origin; } catch { return false; }
    })) {
      return `${url.pathname}${url.search}${url.hash}` || "/";
    }
  } catch {
    // 非法地址直接回退。
  }
  return "/login";
}

export function clientLogoutUrl(homeUrl: string): string | null {
  try {
    return new URL("/sso/logout", homeUrl).toString();
  } catch {
    return null;
  }
}

function notifyOneClient(url: string): Promise<void> {
  return new Promise<void>((resolve) => {
    const frame = document.createElement("iframe");
    frame.src = url;
    frame.style.display = "none";
    frame.referrerPolicy = "no-referrer";
    let settled = false;
    const finish = () => {
      if (settled) return;
      settled = true;
      window.clearTimeout(timer);
      frame.remove();
      resolve();
    };
    const timer = window.setTimeout(finish, 2000);
    frame.onload = () => window.setTimeout(finish, 150);
    frame.onerror = finish;
    document.body.appendChild(frame);
  });
}

/** 通过隐藏 iframe 通知所有接入系统清除本地登录态，单个系统超时不阻塞其余系统。 */
export function notifyClientLogouts(targets: Target[]): Promise<void[]> {
  return Promise.all(
    targets
      .map((target) => clientLogoutUrl(target.homeUrl))
      .filter((url): url is string => !!url)
      .map(notifyOneClient)
  );
}
