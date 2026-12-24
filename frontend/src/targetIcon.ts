export interface TargetIconStyle {
  label: string;
  gradient: string;
  shadow: string;
  foreground: string;
  /** AP-125：robot 表示渲染 Agent Pilot 机器人 SVG，不再显示文字图标。 */
  kind?: "text" | "robot";
}

/** 各目标图标配色与对应站点 .brand-mark 严格保持一致（含文字颜色）。 */
const PRESETS: Record<string, TargetIconStyle> = {
  // Agent Pilot：AP-125 起直接使用项目机器人图标，保留渐变/阴影供无 SVG 场景兜底。
  jira: {
    label: "AP",
    gradient: "hsl(295 72% 46%)",
    shadow: "hsla(295, 72%, 46%, .25)",
    foreground: "#fff",
    kind: "robot"
  },
  // QuantFold：--lime = #b6f36b，深色文字 #141a12。
  quant: {
    label: "QF",
    gradient: "#b6f36b",
    shadow: "rgba(182, 243, 107, .25)",
    foreground: "#141a12"
  },
  // Ledger 收支账簿：linear-gradient(135deg, var(--accent), #7dd3fc)，深色主题 --accent = #4f8cff，白色文字。
  ledger: {
    label: "¥",
    gradient: "linear-gradient(135deg, #4f8cff, #7dd3fc)",
    shadow: "rgba(79, 140, 255, .25)",
    foreground: "#fff"
  }
};

const DEFAULT_ICON: TargetIconStyle = {
  label: "SSO",
  gradient: "linear-gradient(135deg, #2563eb, #4f46e5)",
  shadow: "rgba(37, 99, 235, .25)",
  foreground: "#fff"
};

function initialsOf(name: string): string {
  const words = name.trim().split(/[\s_-]+/).filter(Boolean);
  if (words.length >= 2) {
    return (words[0][0] + words[1][0]).toUpperCase();
  }
  const ascii = name.replace(/[^a-zA-Z0-9]/g, "");
  if (ascii.length >= 2) return ascii.slice(0, 2).toUpperCase();
  return name.trim().slice(0, 2) || "APP";
}

/** 解析接入系统图标文案与配色：配置优先，其次按 clientId，最后按显示名推导。 */
export function resolveTargetIcon(target: {
  clientId: string;
  displayName: string;
  icon?: string | null;
}): TargetIconStyle {
  const preset = PRESETS[target.clientId.toLowerCase()] ?? DEFAULT_ICON;
  const custom = target.icon?.trim();
  return {
    ...preset,
    // 机器人预设优先级最高：即使接入系统配置了图标文案，Agent Pilot 也统一显示项目机器人图标。
    kind: preset.kind === "robot" ? "robot" : "text",
    label: custom ? custom.slice(0, 3) : preset === DEFAULT_ICON ? initialsOf(target.displayName) : preset.label
  };
}
