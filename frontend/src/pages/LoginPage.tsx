import { useEffect, useState } from "react";
import { apiRequest } from "../api";

const ACCOUNT_HINT = "口令均为 123";
const ACCOUNTS = [
  { label: "管理员", email: "admin@sso.com", password: "123", hint: "系统管理员 · 拥有全部权限" },
  { label: "Agent", email: "agent@sso.com", password: "123", hint: "管理员 · 供 Agent 使用" }
];

function param(name: string): string {
  return new URLSearchParams(window.location.search).get(name) ?? "";
}

export default function LoginPage() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [checking, setChecking] = useState(true);
  const [confirmInfo, setConfirmInfo] = useState<{ email: string; displayName: string } | null>(null);

  // 业务系统发起的 SSO 登录才带目标；直接打开登录页则不带，登录后进入管理页。
  const clientId = param("clientId");
  const redirectUri = param("redirectUri");
  const state = param("state");
  const next = param("next");

  // 直接打开登录页时，已登录就进入管理台；业务系统发起的授权保持原流程。
  useEffect(() => {
    if (clientId || redirectUri) {
      setChecking(false);
      return;
    }
    let active = true;
    apiRequest<{ authenticated: boolean }>("/auth/session")
      .then((result) => {
        if (!active) return;
        if (result.authenticated) window.location.replace("/");
        else setChecking(false);
      })
      .catch(() => { if (active) setChecking(false); });
    return () => { active = false; };
  }, [clientId, redirectUri]);

  // 业务系统入口：已有会话则免密换票回跳；直接登录不走这里。
  useEffect(() => {
    if (!clientId || !redirectUri) return;
    let active = true;
    apiRequest<{
      needLogin: boolean;
      needConfirm?: boolean;
      email?: string;
      displayName?: string;
      redirectUrl?: string;
    }>(
      `/auth/authorize?clientId=${encodeURIComponent(clientId)}&redirectUri=${encodeURIComponent(redirectUri)}`
      + `&state=${encodeURIComponent(state)}&next=${encodeURIComponent(next)}&confirm=false`
    ).then((result) => {
      if (!active) return;
      if (result.needConfirm && result.email) {
        setConfirmInfo({ email: result.email, displayName: result.displayName ?? result.email });
        setChecking(false);
        return;
      }
      if (!result.needLogin && result.redirectUrl) window.location.replace(result.redirectUrl);
      setChecking(false);
    }).catch(() => { if (active) setChecking(false); });
    return () => { active = false; };
  }, [clientId, redirectUri]);

  // 用户确认用当前 SSO 账号登录后，才带 confirm=true 换票回跳业务系统。
  const confirmLogin = async () => {
    setBusy(true);
    setError("");
    try {
      const result = await apiRequest<{ needLogin?: boolean; redirectUrl?: string }>(
        `/auth/authorize?clientId=${encodeURIComponent(clientId)}&redirectUri=${encodeURIComponent(redirectUri)}`
        + `&state=${encodeURIComponent(state)}&next=${encodeURIComponent(next)}&confirm=true`
      );
      if (result.needLogin || !result.redirectUrl) {
        setConfirmInfo(null);
        setError("登录状态已失效，请重新输入账号密码。");
        setBusy(false);
        return;
      }
      window.location.replace(result.redirectUrl);
    } catch (err) {
      setError((err as Error).message);
      setBusy(false);
    }
  };

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const result = await apiRequest<{ redirectUrl: string }>("/auth/login", {
        method: "POST",
        body: JSON.stringify({ email, password, clientId, redirectUri, state, next })
      });
      window.location.replace(result.redirectUrl);
    } catch (err) {
      setError((err as Error).message);
      setBusy(false);
    }
  };

  if (checking) {
    return (
      <main className="sso-shell">
        <section className="sso-card">
          <div className="sso-brand">SSO</div>
          <p className="sso-eyebrow">正在检查登录状态…</p>
        </section>
      </main>
    );
  }

  return (
    <main className="sso-shell">
      <section className="sso-card">
        <div className="sso-brand">SSO</div>
        <p className="sso-eyebrow">统一身份认证</p>
        <h1>一次登录，通行所有系统</h1>

        {confirmInfo ? (
          <div className="sso-confirm">
            <p>检测到你已登录 SSO，是否使用以下账号继续登录业务系统？</p>
            <p className="sso-confirm-account"><strong>{confirmInfo.displayName}</strong><span>{confirmInfo.email}</span></p>
            <button type="button" className="sso-button" disabled={busy} onClick={confirmLogin}>
              {busy ? "登录中…" : "使用该账号登录"}
            </button>
            <button type="button" className="sso-link-button" onClick={() => { setConfirmInfo(null); setError(""); }}>
              换其他账号登录
            </button>
            {error && <p className="sso-error">{error}</p>}
          </div>
        ) : (
          <form className="sso-form" onSubmit={submit}>
            <label>邮箱
              <input type="email" required value={email} onChange={(e) => setEmail(e.target.value)} placeholder="name@example.com" />
            </label>
            <label>密码
              <input type="password" required value={password} onChange={(e) => setPassword(e.target.value)} placeholder="输入密码" />
            </label>
            {error && <p className="sso-error">{error}</p>}
            <button className="sso-button" disabled={busy}>{busy ? "登录中…" : "登录"}</button>
          </form>
        )}

        {!confirmInfo ? <div className="sso-accounts">
          <p className="sso-eyebrow">可用账号（{ACCOUNT_HINT}，点击自动填充）</p>
          {ACCOUNTS.map((account) => (
            <button
              key={account.email}
              type="button"
              className="sso-account"
              onClick={() => { setEmail(account.email); setPassword(account.password); setError(""); }}
            >
              <strong>{account.label}</strong>
              <span>{account.email}</span>
              <small>{account.hint}</small>
            </button>
          ))}
        </div> : null}
        <p className="sso-note">本服务为自研 SSO（票据 + 一次性校验，无第三方框架）。</p>
      </section>
    </main>
  );
}
