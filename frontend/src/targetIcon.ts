export interface TargetIconStyle {
  label: string;
  gradient: string;
  shadow: string;
}

const PRESETS: Record<string, TargetIconStyle> = {
  // 与 Agent Pilot 站点 projectAccentColor("AP") 严格一致：hsl(295 72% 46%)。
  jira: {
    label: "AP",
    gradient: "hsl(295 72% 46%)",
    shadow: "hsla(295, 72%, 46%, .25)"
  },
  quant: {
    label: "QF",
    gradient: "linear-gradient(135deg, #0d9488, #059669)",
    shadow: "rgba(13, 148, 136, .25)"
  },
  ledger: {
    label: "¥",
    gradient: "linear-gradient(135deg, #ea580c, #f59e0b)",
    shadow: "rgba(234, 88, 12, .25)"
  }
};

const DEFAULT_ICON: TargetIconStyle = {
  label: "SSO",
  gradient: "linear-gradient(135deg, #2563eb, #4f46e5)",
  shadow: "rgba(37, 99, 235, .25)"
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
    label: custom ? custom.slice(0, 3) : preset === DEFAULT_ICON ? initialsOf(target.displayName) : preset.label
  };
}
