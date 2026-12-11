/**
 * Depois de um deploy, uma aba aberta com o build anterior pede pedaços (/assets/*-hash.js) que já
 * não existem e o React Router mostra "Failed to fetch dynamically imported module". O Vite avisa
 * com o evento `vite:preloadError`; aqui a página recarrega uma vez, já com o index novo.
 *
 * Se o erro voltar logo depois de recarregar, não é build velho (é rede ou servidor): deixa o erro
 * seguir para a tela de erro, em vez de recarregar sem fim.
 */
export const STALE_BUILD_RELOAD_KEY = "velos:stale-build-reload";
const RELOAD_COOLDOWN_MS = 10_000;

interface Deps {
  target: Pick<Window, "addEventListener">;
  storage: Pick<Storage, "getItem" | "setItem">;
  reload: () => void;
  now: () => number;
}

export function installStaleBuildRecovery({ target, storage, reload, now }: Deps): void {
  target.addEventListener("vite:preloadError", (event) => {
    const last = Number(storage.getItem(STALE_BUILD_RELOAD_KEY) ?? 0);
    if (now() - last < RELOAD_COOLDOWN_MS) return;

    storage.setItem(STALE_BUILD_RELOAD_KEY, String(now()));
    event.preventDefault();
    reload();
  });
}
