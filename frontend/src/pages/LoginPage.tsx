import { useEffect, useState } from "react";
import { apiRequest } from "../api";

const ACCOUNT_HINT = "口令均为 123";
const ACCOUNTS = [
  { label: "默认管理员", email: "542153354@qq.com", password: "123", hint: "系统管理员 · 拥有全部权限" },
  { label: "演示用户", email: "demo@sso.com", password: "123", hint: "普通用户 · 用于体验登录流程" }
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
    apiRequest<{ needLogin: boolean; redirectUrl?: string }>(
      `/auth/authorize?clientId=${encodeURIComponent(clientId)}&redirectUri=${encodeURIComponent(redirectUri)}`
      + `&state=${encodeURIComponent(state)}&next=${encodeURIComponent(next)}`
    ).then((result) => {
      if (!active) return;
      if (!result.needLogin && result.redirectUrl) window.location.replace(result.redirectUrl);
    }).catch(() => { /* 未登录时展示表单 */ });
    return () => { active = false; };
  }, [clientId, redirectUri]);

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

        <div className="sso-accounts">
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
        </div>
        <p className="sso-note">本服务为自研 SSO（票据 + 一次性校验，无第三方框架）。</p>
      </section>
    </main>
  );
}
