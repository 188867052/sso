import assert from "node:assert/strict";
import { existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { chromium } from "playwright";

const BASE_URL = (process.env.BASE_URL || "http://127.0.0.1:8083").replace(/\/$/, "");
const EVIDENCE_DIR = process.env.EVIDENCE_DIR
  || path.resolve(process.cwd(), "../../artifacts/ui-evidence/SSO-12");
const CHROME_CANDIDATES = [
  process.env.CHROME_PATH,
  "C:/Program Files/Google/Chrome/Application/chrome.exe",
  "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
].filter(Boolean);
const executablePath = CHROME_CANDIDATES.find((candidate) => existsSync(candidate));

mkdirSync(EVIDENCE_DIR, { recursive: true });

const results = [];
const pageErrors = [];
let browser;

async function step(name, fn) {
  try {
    await fn();
    results.push({ name, ok: true });
    console.log(`[PASS] ${name}`);
  } catch (error) {
    results.push({ name, ok: false, error: String(error?.message ?? error) });
    console.error(`[FAIL] ${name}: ${error?.message ?? error}`);
    throw error;
  }
}

const shot = (name) => path.join(EVIDENCE_DIR, name);

/** 等待业务系统完成 SSO 回调并渲染出真实页面，避免截到「页面加载中…」。 */
async function waitForClientApp(page) {
  await page.waitForFunction(
    () => !document.body.innerText.includes("页面加载中")
      && !document.body.innerText.includes("正在加载项目")
      && document.body.innerText.trim().length > 20,
    null,
    { timeout: 25000 }
  );
  assert.ok(!page.url().includes("error=sso"), `目标系统 SSO 回调失败: ${page.url()}`);
  await page.waitForTimeout(300);
}

try {
  browser = await chromium.launch({ headless: true, executablePath });
  const context = await browser.newContext({ viewport: { width: 1280, height: 860 } });
  const page = await context.newPage();
  page.on("pageerror", (error) => {
    if (page.url().startsWith(BASE_URL)) pageErrors.push(String(error.message ?? error));
  });

  const config = await fetch(`${BASE_URL}/api/sso/config`).then((res) => res.json());
  const jiraTarget = config.targets.find((target) => target.clientId === "jira");
  assert.ok(jiraTarget, "SSO 配置中缺少 jira 目标系统");
  const jiraOrigin = new URL(jiraTarget.homeUrl).origin;

  await step("0. jira 目标登录页图标为 Agent Pilot 机器人", async () => {
    const loginUrl = `${BASE_URL}/login?clientId=jira&redirectUri=${encodeURIComponent(`${jiraTarget.homeUrl}/api/auth/sso/callback`)}&state=e2e-ap-125&next=/`;
    await page.goto(loginUrl, { waitUntil: "networkidle" });
    await page.locator(".sso-chain-icon--target").waitFor({ timeout: 15000 });
    const robotCount = await page.locator(".sso-chain-icon--target svg.ap-robot-icon").count();
    assert.equal(robotCount, 1, "jira 目标图标不是 Agent Pilot 机器人 SVG");
    const iconText = (await page.locator(".sso-chain-icon--target").innerText()).trim();
    assert.equal(iconText, "", `jira 目标图标仍渲染文字：${iconText}`);
    // AP-125 返工：SSO 图标与 Agent Pilot 图标必须等大（此前机器人只画了 34px，比 SSO 小一圈）。
    const ssoIconBox = await page.locator(".sso-chain-icon").first().boundingBox();
    const apIconBox = await page.locator(".sso-chain-icon--target").boundingBox();
    const robotBox = await page.locator(".sso-chain-icon--target svg.ap-robot-icon").boundingBox();
    assert.equal(apIconBox.width, ssoIconBox.width, `Agent Pilot 图标宽度 ${apIconBox.width} 与 SSO ${ssoIconBox.width} 不一致`);
    assert.equal(apIconBox.height, ssoIconBox.height, `Agent Pilot 图标高度 ${apIconBox.height} 与 SSO ${ssoIconBox.height} 不一致`);
    assert.equal(robotBox.width, ssoIconBox.width, `机器人 SVG 实际宽度 ${robotBox.width} 未铺满图标框 ${ssoIconBox.width}`);
    // 浏览器 tab 标题按 AP-125 返工要求改为带 Agent Pilot 品牌。
    assert.equal(await page.title(), "统一身份认证 · Agent Pilot", `浏览器 tab 标题异常：${await page.title()}`);
    const faviconHref = await page.locator('link[rel="icon"]').first().getAttribute("href");
    assert.equal(faviconHref, "/favicon.svg", "缺少机器人 favicon 声明");
    const faviconStatus = await page.evaluate(
      () => fetch("/favicon.svg").then((res) => res.status));
    assert.equal(faviconStatus, 200, `favicon.svg 不可访问：${faviconStatus}`);
    await page.screenshot({ path: shot("00-login-jira-target.png"), fullPage: true });
  });

  await step("1. 登录页点击账号自动填充邮箱与密码", async () => {
    await page.goto(`${BASE_URL}/login`, { waitUntil: "networkidle" });
    await page.locator(".sso-account").first().click();
    assert.equal(await page.locator('input[type="email"]').inputValue(), "admin@sso.com");
    assert.equal(await page.locator('input[type="password"]').inputValue(), "123");
    await page.screenshot({ path: shot("01-login.png"), fullPage: true });
  });

  await step("2. 登录进入管理台并显示 jira / quant 目标", async () => {
    await page.locator(".sso-form .sso-button").click();
    await page.waitForURL((url) => url.pathname === "/", { timeout: 15000 });
    await page.locator(".sso-target-card").first().waitFor({ timeout: 10000 });
    const names = await page.locator(".sso-target-card strong").allTextContents();
    assert.deepEqual(names, config.targets.map((item) => item.displayName), `目标列表异常: ${names}`);
    const icons = await page.locator(".sso-target-icon").allTextContents();
    // 管理台图标按接入系统配置的 icon 文案渲染，线上 quant 配置为「QF」。
    assert.ok(icons.includes("QF"), `目标图标异常: ${icons}`);
    // AP-125 返工：管理台的 Agent Pilot 卡片同样展示机器人 SVG，不再显示「AP」文字。
    const apCard = page.locator(".sso-target-card", { hasText: "Agent Pilot" });
    assert.equal(await apCard.locator(".sso-target-icon svg.ap-robot-icon").count(), 1,
      "管理台 Agent Pilot 卡片图标不是机器人 SVG");
    assert.equal((await apCard.locator(".sso-target-icon").innerText()).trim(), "",
      "管理台 Agent Pilot 卡片仍渲染文字图标");
    const apCardIcon = await apCard.locator(".sso-target-icon").boundingBox();
    const otherIcon = await page.locator(".sso-target-card", { hasText: "QuantFold" }).locator(".sso-target-icon").boundingBox();
    assert.equal(apCardIcon.width, otherIcon.width, "管理台卡片图标宽度不一致");
    assert.equal(apCardIcon.height, otherIcon.height, "管理台卡片图标高度不一致");
    await page.screenshot({ path: shot("02-management.png"), fullPage: true });
  });

  await step("3. 管理台点击 Agent Pilot 直接签票回跳", async () => {
    await page.locator(".sso-target-card", { hasText: "Agent Pilot" }).click();
    await page.waitForURL((url) => url.origin === jiraOrigin, { timeout: 20000 });
    await waitForClientApp(page);
    await page.screenshot({ path: shot("03-jira-entry.png"), fullPage: true });
  });

  await step("4. 全局登出撤销会话并回到登录页", async () => {
    await page.goto(`${BASE_URL}/logout?returnUrl=%2Flogin`);
    await page.waitForURL((url) => url.pathname === "/login", { timeout: 25000 });
    await page.locator(".sso-form").waitFor({ timeout: 10000 });
    await page.screenshot({ path: shot("04-logout.png"), fullPage: true });
  });

  await step("5. 登出后访问管理台被重定向到登录页", async () => {
    await page.goto(`${BASE_URL}/`, { waitUntil: "networkidle" });
    await page.waitForURL((url) => url.pathname === "/login", { timeout: 10000 });
  });

  await step("6. 已登录访问 /login 自动进入管理台", async () => {
    await page.locator(".sso-account").first().click();
    await page.locator(".sso-form .sso-button").click();
    await page.waitForURL((url) => url.pathname === "/", { timeout: 15000 });
    await page.goto(`${BASE_URL}/login`, { waitUntil: "networkidle" });
    await page.waitForURL((url) => url.pathname === "/", { timeout: 10000 });
  });

  await step("7. 业务系统发起登录时二次确认并换票回跳", async () => {
    const redirectUri = `${jiraOrigin}/api/auth/sso/callback`;
    const authorizeUrl = `${BASE_URL}/login?clientId=jira`
      + `&redirectUri=${encodeURIComponent(redirectUri)}&state=e2e&next=%2F`;
    await page.goto(authorizeUrl, { waitUntil: "networkidle" });
    await page.locator(".sso-confirm").waitFor({ timeout: 10000 });
    assert.match(await page.locator(".sso-confirm").innerText(), /检测到你已登录 SSO/);
    await page.locator(".sso-chain-icon--target").waitFor({ timeout: 10000 });
    // AP-125 起目标图标是 Agent Pilot 机器人 SVG，不再渲染「AP」文字。
    assert.equal(
      await page.locator(".sso-chain-icon--target svg.ap-robot-icon").count(),
      1,
      "二次确认页 jira 目标图标不是机器人 SVG"
    );
    assert.equal(
      (await page.locator(".sso-chain-icon--target").innerText()).trim(),
      "",
      "二次确认页 jira 目标图标仍渲染文字"
    );
    assert.ok((await page.locator(".sso-chain").innerText()).includes(jiraTarget.displayName), "链条未显示目标系统名称");
    // QH-39: 从 Agent Pilot 进入时浏览器 tab 图标与标题使用 Agent Pilot 站点图标
    assert.equal(await page.locator('link[rel="icon"]').getAttribute("href"), "/favicon.svg",
      "从 Agent Pilot 进入时 SSO 页 favicon 不是 Agent Pilot 图标");
    assert.ok((await page.title()).includes(jiraTarget.displayName),
      `从 Agent Pilot 进入时标题未包含 ${jiraTarget.displayName}：${await page.title()}`);
    const ssoIcon = await page.locator(".sso-chain-icon").first().boundingBox();
    const apIcon = await page.locator(".sso-chain-icon--target").boundingBox();
    assert.equal(apIcon.width, ssoIcon.width, "Agent Pilot 图标宽度与 SSO 图标不一致");
    assert.equal(apIcon.height, ssoIcon.height, "Agent Pilot 图标高度与 SSO 图标不一致");
    await page.screenshot({ path: shot("05-confirm.png"), fullPage: true });
    await page.locator(".sso-confirm .sso-button").click();
    await page.waitForURL((url) => url.origin === jiraOrigin, { timeout: 20000 });
    await waitForClientApp(page);
    // AP-107 起 Agent Pilot 站点品牌徽标也是机器人 SVG，与 SSO 登录页保持同款图标。
    await page.locator(".brand-mark .ap-robot-icon").first().waitFor({ timeout: 10000 });
    await page.screenshot({ path: shot("06-confirm-entry.png"), fullPage: true });
  });

  await step("8. Ledger 图标与 SSO 图标等大且配色与 Ledger 站点一致", async () => {
    await page.goto(`${BASE_URL}/logout?returnUrl=%2Flogin`, { waitUntil: "networkidle" });
    await page.waitForURL((url) => url.pathname === "/login", { timeout: 25000 });
    await page.locator(".sso-account").first().click();
    await page.locator(".sso-form .sso-button").click();
    await page.waitForURL((url) => url.pathname === "/", { timeout: 15000 });
    const ledger = config.targets.find((target) => target.clientId === "ledger");
    assert.ok(ledger, "SSO 配置中缺少 ledger 目标系统");
    const ledgerOrigin = new URL(ledger.homeUrl).origin;
    const authorizeUrl = `${BASE_URL}/login?clientId=ledger`
      + `&redirectUri=${encodeURIComponent(`${ledgerOrigin}/api/auth/sso/callback`)}&state=e2e-ledger&next=%2F`;
    await page.goto(authorizeUrl, { waitUntil: "networkidle" });
    await page.locator(".sso-chain-icon--target").waitFor({ timeout: 10000 });
    // LEDGER-17: 从收支账簿进入时浏览器 tab 图标与标题使用收支账簿站点图标
    assert.equal(await page.locator('link[rel="icon"]').getAttribute("href"), "/target-icons/ledger.svg",
      "从收支账簿进入时 SSO 页 favicon 不是收支账簿站点图标");
    assert.ok((await page.title()).includes(ledger.displayName),
      `从收支账簿进入时标题未包含 ${ledger.displayName}：${await page.title()}`);
    const ssoIcon = await page.locator(".sso-chain-icon").first().boundingBox();
    const ledgerIcon = await page.locator(".sso-chain-icon--target").boundingBox();
    assert.ok(ssoIcon && ledgerIcon, "图标未渲染");
    assert.equal(ledgerIcon.width, ssoIcon.width, "Ledger 图标宽度与 SSO 图标不一致");
    assert.equal(ledgerIcon.height, ssoIcon.height, "Ledger 图标高度与 SSO 图标不一致");
    const readStyle = (selector) => page.locator(selector).first().evaluate((el) => {
      const style = getComputedStyle(el);
      return {
        background: style.backgroundColor,
        backgroundImage: style.backgroundImage,
        color: style.color
      };
    });
    const ledgerSsoStyle = await readStyle(".sso-chain-icon--target");
    await page.screenshot({ path: shot("07-ledger-confirm.png"), fullPage: true });
    await page.locator(".sso-confirm .sso-button").click();
    await page.waitForURL((url) => url.origin === ledgerOrigin, { timeout: 20000 });
    await page.locator(".brand-mark").first().waitFor({ timeout: 15000 });
    const ledgerBrandStyle = await readStyle(".brand-mark");
    assert.equal(ledgerSsoStyle.backgroundImage, ledgerBrandStyle.backgroundImage,
      `SSO 页 Ledger 图标渐变 ${ledgerSsoStyle.backgroundImage} 与 Ledger 站点 ${ledgerBrandStyle.backgroundImage} 不一致`);
    assert.equal(ledgerSsoStyle.color, ledgerBrandStyle.color,
      `SSO 页 Ledger 图标文字色 ${ledgerSsoStyle.color} 与 Ledger 站点 ${ledgerBrandStyle.color} 不一致`);
    await page.screenshot({ path: shot("08-ledger-entry.png"), fullPage: true });
  });

  await step("9. QuantFold 图标配色与 QuantFold 站点 brand-mark 一致", async () => {
    await page.goto(`${BASE_URL}/logout?returnUrl=%2Flogin`, { waitUntil: "networkidle" });
    await page.waitForURL((url) => url.pathname === "/login", { timeout: 25000 });
    await page.locator(".sso-account").first().click();
    await page.locator(".sso-form .sso-button").click();
    await page.waitForURL((url) => url.pathname === "/", { timeout: 15000 });
    const quant = config.targets.find((target) => target.clientId === "quant");
    assert.ok(quant, "SSO 配置中缺少 quant 目标系统");
    const quantOrigin = new URL(quant.homeUrl).origin;
    const authorizeUrl = `${BASE_URL}/login?clientId=quant`
      + `&redirectUri=${encodeURIComponent(`${quantOrigin}/api/auth/sso/callback`)}&state=e2e-quant&next=%2F`;
    await page.goto(authorizeUrl, { waitUntil: "networkidle" });
    await page.locator(".sso-chain-icon--target").waitFor({ timeout: 10000 });
    // QH-39: 从 QuantFold 进入时浏览器 tab 图标与标题使用 QuantFold 站点图标
    assert.equal(await page.locator('link[rel="icon"]').getAttribute("href"), "/target-icons/quant.svg",
      "从 QuantFold 进入时 SSO 页 favicon 不是 QuantFold 图标");
    assert.ok((await page.title()).includes(quant.displayName),
      `从 QuantFold 进入时标题未包含 ${quant.displayName}：${await page.title()}`);
    const readStyle = (selector) => page.locator(selector).first().evaluate((el) => {
      const style = getComputedStyle(el);
      return {
        background: style.backgroundColor,
        backgroundImage: style.backgroundImage,
        color: style.color
      };
    });
    const quantSsoStyle = await readStyle(".sso-chain-icon--target");
    await page.screenshot({ path: shot("09-quant-confirm.png"), fullPage: true });
    await page.locator(".sso-confirm .sso-button").click();
    await page.waitForURL((url) => url.origin === quantOrigin, { timeout: 20000 });
    await waitForClientApp(page);
    await page.locator(".brand-mark").first().waitFor({ timeout: 10000 });
    const quantBrandStyle = await readStyle(".brand-mark");
    assert.equal(quantSsoStyle.background, quantBrandStyle.background,
      `SSO 页 QuantFold 图标颜色 ${quantSsoStyle.background} 与 QuantFold 站点 ${quantBrandStyle.background} 不一致`);
    assert.equal(quantSsoStyle.color, quantBrandStyle.color,
      `SSO 页 QuantFold 图标文字色 ${quantSsoStyle.color} 与 QuantFold 站点 ${quantBrandStyle.color} 不一致`);
    await page.screenshot({ path: shot("10-quant-entry.png"), fullPage: true });
  });

  await step("10. 从 Agent Pilot 退出登录必须撤销 SSO 会话且不出现二次确认", async () => {
    await page.goto(`${BASE_URL}/logout?returnUrl=%2Flogin`, { waitUntil: "networkidle" });
    await page.waitForURL((url) => url.pathname === "/login", { timeout: 25000 });
    await page.locator(".sso-account").first().click();
    await page.locator(".sso-form .sso-button").click();
    await page.waitForURL((url) => url.pathname === "/", { timeout: 15000 });
    await page.locator(".sso-target-card", { hasText: "Agent Pilot" }).click();
    await page.waitForURL((url) => url.origin === jiraOrigin, { timeout: 20000 });
    await waitForClientApp(page);

    await page.getByRole("button", { name: /退出/ }).first().click();
    await page.waitForURL((url) => url.pathname === "/login" && url.search.includes("clientId=jira"), { timeout: 25000 });
    await page.locator(".sso-form").waitFor({ timeout: 10000 });
    assert.equal(await page.locator(".sso-confirm").count(), 0, "登出后仍显示「检测到你已登录 SSO」二次确认页");
    const session = await page.evaluate(() => fetch("/api/auth/session").then((res) => res.json()));
    assert.equal(session.authenticated, false, "登出后 SSO 会话仍有效");
    await page.screenshot({ path: shot("11-ap-logout-no-confirm.png"), fullPage: true });
  });

  assert.deepEqual(pageErrors, [], `SSO 页面脚本错误: ${pageErrors.join("; ")}`);
} finally {
  if (browser) await browser.close();
}

const report = {
  at: new Date().toISOString(),
  baseUrl: BASE_URL,
  evidenceDir: EVIDENCE_DIR,
  passed: results.filter((item) => item.ok).length,
  failed: results.filter((item) => !item.ok).length,
  pageErrors,
  steps: results,
  screenshots: ["01-login.png", "02-management.png", "03-jira-entry.png",
    "04-logout.png", "05-confirm.png", "06-confirm-entry.png", "07-ledger-confirm.png",
    "08-ledger-entry.png", "09-quant-confirm.png", "10-quant-entry.png", "11-ap-logout-no-confirm.png"]
};
writeFileSync(path.join(EVIDENCE_DIR, "report.json"), JSON.stringify(report, null, 2), "utf8");
console.log(`\nE2E UI test: ${report.passed}/${results.length} passed, evidence: ${EVIDENCE_DIR}`);
