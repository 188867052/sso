import { memo, useCallback, useMemo, useState } from "react";
import { apiRequest } from "../api";
import { buildAuthorizeUrl } from "../auth";
import { useActiveEffect } from "../hooks";
import { TargetChain } from "../components/TargetChain";
import { applyTargetBrand } from "../documentBrand";
import type { Target } from "../types";

const ACCOUNT_HINT = "口令均为 123";
const ACCOUNTS = [
  { label: "管理员", email: "admin@sso.com", password: "123", hint: "系统管理员 · 拥有全部权限" },
  { label: "Agent", email: "agent@sso.com", password: "123", hint: "管理员 · 供 Agent 使用" }
];

interface AccountButtonProps {
  account: (typeof ACCOUNTS)[number];
  onPick: (email: string, password: string) => void;
}

const AccountButton = memo(function AccountButton({ account, onPick }: AccountButtonProps) {
  return (
    <button
      type="button"
      className="sso-account"
      onClick={() => onPick(account.email, account.password)}
    >
      <strong>{account.label}</strong>
      <span>{account.email}</span>
      <small>{account.hint}</small>
    </button>
  );
});

export default function LoginPage() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [checking, setChecking] = useState(true);
  const [confirmInfo, setConfirmInfo] = useState<{ email: string; displayName: string } | null>(null);
  const [target, setTarget] = useState<Target | null>(null);

  // 业务系统发起的 SSO 登录才带目标；直接打开登录页则不带，登录后进入管理页。
  const query = useMemo(() => new URLSearchParams(window.location.search), []);
  const clientId = query.get("clientId") ?? "";
  const redirectUri = query.get("redirectUri") ?? "";
  const state = query.get("state") ?? "";
  const next = query.get("next") ?? "";

  // 业务系统发起的授权：读取目标系统信息，用于展示「SSO 🔗 目标系统」图标链。
  useActiveEffect((isActive) => {
    if (!clientId) return;
    apiRequest<{ targets: Target[] }>("/sso/config")
      .then((result) => {
        if (!isActive()) return;
        const matched = (result.targets ?? []).find((item) => item.clientId === clientId);
        setTarget(matched ?? { clientId, displayName: clientId, redirectUri, homeUrl: "" });
      })
      .catch(() => {
        if (isActive()) setTarget({ clientId, displayName: clientId, redirectUri, homeUrl: "" });
      });
  }, [clientId, redirectUri]);

  // QH-39: 按来源业务系统切换浏览器 tab 图标与标题（Quant Hub → QH，Agent Pilot → AP 机器人）。
  useActiveEffect(() => {
    applyTargetBrand(target);
    return () => applyTargetBrand(null);
  }, [target]);

  // 直接打开登录页时，已登录就进入管理台；业务系统发起的授权保持原流程。
  useActiveEffect((isActive) => {
    if (clientId || redirectUri) {
      setChecking(false);
      return;
    }
    apiRequest<{ authenticated: boolean }>("/auth/session")
      .then((result) => {
        if (!isActive()) return;
        if (result.authenticated) window.location.replace("/");
        else setChecking(false);
      })
      .catch(() => { if (isActive()) setChecking(false); });
  }, [clientId, redirectUri]);

  // 业务系统入口：已有会话则免密换票回跳；直接登录不走这里。
  useActiveEffect((isActive) => {
    if (!clientId || !redirectUri) return;
    apiRequest<{
      needLogin: boolean;
      needConfirm?: boolean;
      email?: string;
      displayName?: string;
      redirectUrl?: string;
    }>(buildAuthorizeUrl({ clientId, redirectUri, state, next, confirm: false }))
      .then((result) => {
        if (!isActive()) return;
        if (result.needConfirm && result.email) {
          setConfirmInfo({ email: result.email, displayName: result.displayName ?? result.email });
          setChecking(false);
          return;
        }
        if (!result.needLogin && result.redirectUrl) window.location.replace(result.redirectUrl);
        setChecking(false);
      }).catch(() => { if (isActive()) setChecking(false); });
  }, [clientId, redirectUri, state, next]);

  // 用户确认用当前 SSO 账号登录后，才带 confirm=true 换票回跳业务系统。
  const confirmLogin = async () => {
    setBusy(true);
    setError("");
    try {
      const result = await apiRequest<{ needLogin?: boolean; redirectUrl?: string }>(
        buildAuthorizeUrl({ clientId, redirectUri, state, next, confirm: true })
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

  const pickAccount = useCallback((pickedEmail: string, pickedPassword: string) => {
    setEmail(pickedEmail);
    setPassword(pickedPassword);
    setError("");
  }, []);

  if (checking) {
    return (
      <main className="sso-shell">
        <section className="sso-card">
          <TargetChain target={target} />
          <p className="sso-eyebrow">正在检查登录状态…</p>
        </section>
      </main>
    );
  }

  return (
    <main className="sso-shell">
      <section className="sso-card">
        <TargetChain target={target} />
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
            <AccountButton key={account.email} account={account} onPick={pickAccount} />
          ))}
        </div> : null}
        <p className="sso-note">本服务为自研 SSO（票据 + 一次性校验，无第三方框架）。</p>
      </section>
    </main>
  );
}
