import { useEffect, useRef, useState } from "react";
import { apiRequest } from "../api";
import { notifyClientLogouts, safeReturnUrl } from "../logout";
import type { Target } from "../types";

const RETURN_URL = new URLSearchParams(window.location.search).get("returnUrl");

/** 全局登出：撤销 SSO 会话，并通知所有接入系统清除本地登录态。 */
export default function LogoutPage() {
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

      const returnUrl = safeReturnUrl(RETURN_URL, targets);
      try {
        await apiRequest("/auth/logout", { method: "POST" });
      } catch {
        // 会话可能已过期，继续清理各系统。
      }

      setMessage("正在清理各系统登录状态…");
      await notifyClientLogouts(targets);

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
