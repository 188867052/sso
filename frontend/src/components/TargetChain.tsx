import { memo } from "react";
import { resolveTargetIcon } from "../targetIcon";
import type { Target } from "../types";
import { RobotIcon } from "./RobotIcon";

interface TargetChainProps {
  /** null 表示未指定目标系统（直接打开登录页），只显示 SSO 图标。 */
  target: Target | null;
}

/** SSO 图标与目标系统图标以链条相连，直观表达「一次登录，跳转目标系统」。 */
export const TargetChain = memo(function TargetChain({ target }: TargetChainProps) {
  if (!target) return <div className="sso-brand">SSO</div>;

  const icon = resolveTargetIcon(target);
  const label = target.displayName;

  return (
    <div className="sso-chain" aria-label={target ? `SSO 单点登录到 ${label}` : "SSO 单点登录"}>
      <div className="sso-chain-node">
        <div className="sso-brand sso-chain-icon">SSO</div>
        <span className="sso-chain-label">SSO 认证</span>
      </div>
      <div className="sso-chain-link" aria-hidden="true">
        <svg width="60" height="24" viewBox="0 0 60 24" fill="none">
          <path d="M2 12h13M45 12h13" stroke="#bfdbfe" strokeWidth="2" strokeDasharray="2 3" strokeLinecap="round" />
          <rect x="19" y="6.5" width="15" height="11" rx="5.5" transform="rotate(-22 26.5 12)" stroke="#2563eb" strokeWidth="2.2" />
          <rect x="26" y="6.5" width="15" height="11" rx="5.5" transform="rotate(-22 33.5 12)" stroke="#2563eb" strokeWidth="2.2" />
        </svg>
      </div>
      <div className="sso-chain-node">
        <div
          className={`sso-chain-icon sso-chain-icon--target${icon.kind === "robot" ? " sso-chain-icon--robot" : ""}`}
          style={
            icon.kind === "robot"
              ? undefined
              : { background: icon.gradient, color: icon.foreground, boxShadow: `0 8px 20px ${icon.shadow}` }
          }
          data-target-icon={icon.label}
        >
          {icon.kind === "robot" ? <RobotIcon size={52} /> : icon.label}
        </div>
        <span className="sso-chain-label" title={label}>{label}</span>
      </div>
    </div>
  );
});
