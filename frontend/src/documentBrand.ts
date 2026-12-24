import { resolveTargetIcon } from "./targetIcon";
import type { Target } from "./types";

/** QH-39 / LEDGER-17: 按来源业务系统切换 SSO 登录页的浏览器 tab 图标与标题。 */
const TARGET_FAVICONS: Record<string, string> = {
  jira: "/favicon.svg",
  quant: "/target-icons/quant.svg",
  ledger: "/target-icons/ledger.svg"
};

const DEFAULT_TITLE = "统一身份认证 · Agent Pilot";
const DEFAULT_FAVICON = "/favicon.svg";

function iconDataUri(icon: ReturnType<typeof resolveTargetIcon>): string {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">`
    + `<rect x="2" y="2" width="60" height="60" rx="16" fill="${icon.gradient}"/>`
    + `<text x="32" y="41" text-anchor="middle" font-family="system-ui,sans-serif" font-size="26" font-weight="700" fill="${icon.foreground}">${icon.label}</text>`
    + `</svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}

export function applyTargetBrand(target: Target | null): void {
  const favicon = document.querySelector<HTMLLinkElement>('link[rel="icon"]');
  if (!target) {
    if (favicon) favicon.setAttribute("href", DEFAULT_FAVICON);
    document.title = DEFAULT_TITLE;
    return;
  }
  const key = target.clientId.toLowerCase();
  const href = TARGET_FAVICONS[key] ?? iconDataUri(resolveTargetIcon(target));
  if (favicon) favicon.setAttribute("href", href);
  document.title = `统一身份认证 · ${target.displayName || target.clientId}`;
}
