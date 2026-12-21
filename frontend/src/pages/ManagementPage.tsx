import { useEffect, useState } from "react";
import { apiRequest } from "../api";

interface Target {
  clientId: string;
  displayName: string;
  redirectUri: string;
  homeUrl: string;
}

interface Session {
  authenticated: boolean;
  email: string | null;
  displayName: string | null;
}

export default function ManagementPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [targets, setTargets] = useState<Target[]>([]);
  const [error, setError] = useState("");
  const [pending, setPending] = useState("");

  useEffect(() => {
    let active = true;
    apiRequest<Session>("/auth/session")
      .then((result) => { if (active) setSession(result); })
      .catch(() => { if (active) window.location.replace("/login"); });
    apiRequest<{ targets: Target[] }>("/sso/config")
      .then((result) => { if (active) setTargets(result.targets ?? []); })
      .catch(() => {});
    return () => { active = false; };
  }, []);

  if (session && !session.authenticated) {
    window.location.replace("/login");
    return null;
  }

  const enter = async (target: Target) => {
    setPending(target.clientId);
    setError("");
    try {
      // 走 SSO 授权端点：已有会话则直接签发票据回跳业务系统。
      const result = await apiRequest<{ needLogin: boolean; redirectUrl?: string }>(
        `/auth/authorize?clientId=${encodeURIComponent(target.clientId)}`
        + `&redirectUri=${encodeURIComponent(target.redirectUri)}`
        + `&state=${encodeURIComponent(String(Date.now()))}&next=%2F`
      );
      if (result.needLogin || !result.redirectUrl) {
        window.location.replace("/login");
        return;
      }
      window.location.replace(result.redirectUrl);
    } catch (err) {
      setError((err as Error).message);
      setPending("");
    }
  };

  const logout = async () => {
    await apiRequest("/auth/logout", { method: "POST" }).catch(() => {});
    window.location.replace("/login");
  };

  return (
    <main className="sso-shell">
      <section className="sso-card sso-manage">
        <div className="sso-brand">SSO</div>
        <p className="sso-eyebrow">统一身份认证 · 管理台</p>
        <h1>选择要进入的系统</h1>
        {session?.email && (
          <p className="sso-target">
            当前账号 <strong>{session.displayName || session.email}</strong>（{session.email}）
          </p>
        )}

        <div className="sso-targets">
          {targets.map((target) => (
            <button
              key={target.clientId}
              type="button"
              className="sso-target-card"
              disabled={!!pending}
              onClick={() => enter(target)}
            >
              <strong>{target.displayName}</strong>
              <span>{pending === target.clientId ? "正在进入…" : "点击进入"}</span>
            </button>
          ))}
          {targets.length === 0 && <p className="sso-error">暂无可用的接入系统。</p>}
        </div>

        {error && <p className="sso-error">{error}</p>}
        <button type="button" className="sso-logout" onClick={logout}>退出登录</button>
      </section>
    </main>
  );
}
