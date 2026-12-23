import { useEffect } from "react";
import LoginPage from "./pages/LoginPage";
import LogoutPage from "./pages/LogoutPage";
import ManagementPage from "./pages/ManagementPage";

/** 仅三个静态入口，用原生 location 分发，避免引入完整路由框架。 */
export default function App() {
  const path = window.location.pathname;

  useEffect(() => {
    if (path !== "/" && path !== "/login" && path !== "/logout") {
      window.location.replace("/");
    }
  }, [path]);

  if (path === "/login") return <LoginPage />;
  if (path === "/logout") return <LogoutPage />;
  return <ManagementPage />;
}
