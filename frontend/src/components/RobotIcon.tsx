import { useId } from "react";

/**
 * AP-125：与 Agent Pilot 站点一致的机器人徽标（同一份 SVG 取自 Agent Pilot 的 RobotIcon），
 * 用于登录页右侧目标系统图标，替换原来只有文字的「AP」色块。
 */
export function RobotIcon({ size = 34, label = "Agent Pilot" }: { size?: number; label?: string }) {
  const gradientId = useId();
  return (
    <svg className="ap-robot-icon" width={size} height={size} viewBox="0 0 32 32" role="img" aria-label={label}>
      <defs>
        <linearGradient id={gradientId} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#7c3aed" />
          <stop offset="1" stopColor="#2563eb" />
        </linearGradient>
      </defs>
      <rect width="32" height="32" rx="8" fill={`url(#${gradientId})`} />
      <path d="M16 4.5v3.5" fill="none" stroke="#ffffff" strokeWidth="2" strokeLinecap="round" />
      <circle cx="16" cy="4.2" r="1.8" fill="#ffffff" />
      <rect x="7" y="9" width="18" height="15" rx="4" fill="#ffffff" />
      <circle cx="12.5" cy="15.5" r="2" fill="#2563eb" />
      <circle cx="19.5" cy="15.5" r="2" fill="#2563eb" />
      <path d="M12 20.5h8" fill="none" stroke="#7c3aed" strokeWidth="1.8" strokeLinecap="round" />
      <path d="M5 14.5v4M27 14.5v4" fill="none" stroke="#ffffff" strokeWidth="2" strokeLinecap="round" />
    </svg>
  );
}
