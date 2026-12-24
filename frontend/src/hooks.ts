import { useEffect, type DependencyList } from "react";

/**
 * SSO-21: 统一异步 effect 的 active 生命周期守卫，避免每个页面重复
 * `let active = true; ... return () => { active = false; };` 模板代码。
 */
export function useActiveEffect(
  effect: (isActive: () => boolean) => void | (() => void),
  deps: DependencyList
): void {
  useEffect(() => {
    let active = true;
    const cleanup = effect(() => active);
    return () => {
      active = false;
      if (typeof cleanup === "function") cleanup();
    };
  }, deps);
}
