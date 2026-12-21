import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { apiRequest } from "../api";

interface Target {
  clientId: string;
  displayName: string;
  redirectUri: string;
  homeUrl: string;
}

/** 只接受本 SSO 已登记系统的地址，或站内相对路径，避免退出页被当成开放重定向。 */
function safeReturnUrl(raw: string | null, targets: Target[]): string {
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

function clientLogoutUrl(homeUrl: string): string | null {
  try {
    return new URL("/sso/logout", homeUrl).toString();
  } catch {
    return null;
  }
}

/** 全局登出：撤销 SSO 会话，并通知所有接入系统清除本地登录态。 */
export default function LogoutPage() {
  const [params] = useSearchParams();
  const [message, setMessage] = useState("正在退出所有系统…");
  const handled = useRef(false);

  useEffect(() => {
    if (handled.current) return;
    handled.current = true;

    (async () => {
      let targets: Target[] = [];
      try {
        const config = await apiRequest<{ targets: Target[] }>("/sso/config");
        targets = config.targets ?? [];
      } catch {
        // 配置不可用时仍能撤销本会话。
      }

      const returnUrl = safeReturnUrl(params.get("returnUrl"), targets);
      try {
        await apiRequest("/auth/logout", { method: "POST" });
      } catch {
        // 会话可能已过期，继续清理各系统。
      }

      setMessage("正在清理各系统登录状态…");
      await Promise.all(targets.map((target) => new Promise<void>((resolve) => {
        const url = clientLogoutUrl(target.homeUrl);
        if (!url) {
          resolve();
          return;
        }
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
      })));

      window.location.replace(returnUrl);
    })();
  }, []);

  return (
    <main className="sso-shell">
      <section className="sso-card">
        <div className="sso-brand">SSO</div>
        <p className="sso-eyebrow">统一身份认证</p>
        <h1>{message}</h1>
      </section>
    </main>
  );
}
