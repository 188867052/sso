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
  const [loadingTargets, setLoadingTargets] = useState(true);

  const loadTargets = async () => {
    setLoadingTargets(true);
    try {
      const result = await apiRequest<{ targets: Target[] }>("/sso/config");
      setTargets(result.targets ?? []);
    } catch (err) {
      setTargets([]);
      setError((err as Error).message || "加载接入系统失败");
    } finally {
      setLoadingTargets(false);
    }
  };

  useEffect(() => {
    let active = true;
    apiRequest<Session>("/auth/session")
      .then((result) => { if (active) setSession(result); })
      .catch(() => { if (active) window.location.replace("/login"); });
    void loadTargets();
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
      // 管理台点击即视为用户已确认所选系统，带 confirm=true 直接换票回跳。
      const result = await apiRequest<{ needLogin?: boolean; redirectUrl?: string }>(
        `/auth/authorize?clientId=${encodeURIComponent(target.clientId)}`
        + `&redirectUri=${encodeURIComponent(target.redirectUri)}`
        + `&state=${encodeURIComponent(String(Date.now()))}&next=%2F&confirm=true`
      );
      if (result.needLogin) {
        window.location.replace("/login");
        return;
      }
      if (!result.redirectUrl) {
        setError("暂未能进入该系统，请重试。");
        setPending("");
        return;
      }
      window.location.replace(result.redirectUrl);
    } catch (err) {
      setError((err as Error).message);
      setPending("");
    }
  };

  const logout = () => {
    // 统一走 SSO 退出页：撤销会话并通知所有接入系统，避免只退出当前系统。
    window.location.assign("/logout?returnUrl=%2Flogin");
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
          {loadingTargets && <p className="sso-target">正在加载接入系统…</p>}
          {!loadingTargets && targets.length === 0 && (
            <>
              <p className="sso-error">{error || "暂无可用的接入系统。"}</p>
              <button type="button" className="sso-link-button" onClick={() => { setError(""); void loadTargets(); }}>
                重新加载
              </button>
            </>
          )}
        </div>

        {error && targets.length > 0 && <p className="sso-error">{error}</p>}
        <button type="button" className="sso-logout" onClick={logout}>退出登录</button>
      </section>
    </main>
  );
}
