import { memo, useCallback, useEffect, useState } from "react";
import { apiRequest } from "../api";
import { buildAuthorizeUrl } from "../auth";
import { useActiveEffect } from "../hooks";
import { resolveTargetIcon } from "../targetIcon";
import { RobotIcon } from "../components/RobotIcon";
import type { Session, Target } from "../types";

interface TargetCardProps {
  target: Target;
  pending: boolean;
  busy: boolean;
  onEnter: (target: Target) => void;
}

/** 隔离目标卡片渲染，输入框/错误态变化时不重渲染其它卡片。 */
const TargetCard = memo(function TargetCard({ target, pending, busy, onEnter }: TargetCardProps) {
  const icon = resolveTargetIcon(target);
  return (
    <button
      type="button"
      className="sso-target-card"
      disabled={busy}
      onClick={() => onEnter(target)}
    >
      <span
        className={`sso-target-icon${icon.kind === "robot" ? " sso-target-icon--robot" : ""}`}
        style={
          icon.kind === "robot"
            ? undefined
            : { background: icon.gradient, color: icon.foreground, boxShadow: `0 6px 14px ${icon.shadow}` }
        }
        aria-hidden="true"
      >
        {icon.kind === "robot" ? <RobotIcon size={40} /> : icon.label}
      </span>
      <span className="sso-target-meta">
        <strong>{target.displayName}</strong>
        <span>{pending ? "正在进入…" : "点击进入"}</span>
      </span>
    </button>
  );
});

export default function ManagementPage() {
  const [session, setSession] = useState<Session | null>(null);
  const [targets, setTargets] = useState<Target[]>([]);
  const [error, setError] = useState("");
  const [pending, setPending] = useState("");
  const [loadingTargets, setLoadingTargets] = useState(true);

  const loadTargets = useCallback(async () => {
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
  }, []);

  useActiveEffect((isActive) => {
    apiRequest<Session>("/auth/session")
      .then((result) => { if (isActive()) setSession(result); })
      .catch(() => { if (isActive()) window.location.replace("/login"); });
    void loadTargets();
  }, [loadTargets]);

  useEffect(() => {
    if (session && !session.authenticated) window.location.replace("/login");
  }, [session]);

  const enter = useCallback(async (target: Target) => {
    setPending(target.clientId);
    setError("");
    try {
      // 管理台点击即视为用户已确认所选系统，带 confirm=true 直接换票回跳。
      const result = await apiRequest<{ needLogin?: boolean; redirectUrl?: string }>(
        buildAuthorizeUrl({
          clientId: target.clientId,
          redirectUri: target.redirectUri,
          state: String(Date.now()),
          next: "/",
          confirm: true
        })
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
  }, []);

  const logout = useCallback(() => {
    // 统一走 SSO 退出页：撤销会话并通知所有接入系统，避免只退出当前系统。
    window.location.assign("/logout?returnUrl=%2Flogin");
  }, []);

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
            <TargetCard
              key={target.clientId}
              target={target}
              pending={pending === target.clientId}
              busy={!!pending}
              onEnter={enter}
            />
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
