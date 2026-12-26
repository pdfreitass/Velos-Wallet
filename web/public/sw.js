/*
 * PWA instalável (spec 009, ADR 0010) e lembretes por notificação (spec 018, ADR 0025).
 *
 * Fetch: existe porque o Chrome exige um fetch handler para mostrar o ícone de instalar. Não guarda
 * nada (sem Cache Storage) e nunca intercepta /api nem métodos diferentes de GET: o navegador vai à
 * rede como se ele não existisse.
 *
 * Push: mostra SEMPRE a notificação. O Safari não aceita push invisível e revoga a permissão de
 * quem recebe um sem mostrar nada.
 */
const FALLBACK_URL = "/transacoes/nova";
const LIMITS_URL = "/limites";

self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", (event) => event.waitUntil(self.clients.claim()));
self.addEventListener("fetch", () => {
  // Sem respondWith de propósito. Se o Chrome deixar de contar um handler vazio, a troca é:
  // if (event.request.mode === "navigate" && event.request.method === "GET") event.respondWith(fetch(event.request));
});

self.addEventListener("push", (event) => {
  let data = {};
  try {
    data = event.data ? event.data.json() : {};
  } catch {
    data = { body: event.data ? event.data.text() : "" };
  }

  const title = typeof data.title === "string" && data.title ? data.title : "Velos Wallet";
  const url = safePath(data.url);
  event.waitUntil(
    self.registration.showNotification(title, {
      body: typeof data.body === "string" ? data.body : "",
      icon: "/icons/icon-192.png",
      badge: "/icons/icon-192.png",
      // Um aviso novo substitui o anterior, em vez de empilhar. O de limite tem lugar próprio (spec 029): sai
      // poucas vezes, e o lembrete da noite, pouco depois, apagava-o da tela antes de ser lido.
      tag: url === LIMITS_URL ? "velos-limite" : "velos-lembrete",
      data: { url },
    }),
  );
});

self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  const url = safePath(event.notification.data && event.notification.data.url);

  event.waitUntil(
    (async () => {
      const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
      const open = windows.find((client) => new URL(client.url).origin === self.location.origin);
      if (open) {
        await open.focus();
        try {
          await open.navigate(url);
          return;
        } catch {
          // Janela não controlada por este service worker: abre outra.
        }
      }
      await self.clients.openWindow(url);
    })(),
  );
});

/**
 * Só caminhos do próprio app. Lido como URL, e não por prefixo: "/\exemplo.com" começa com "/"
 * mas o navegador lê "\\" como "/" e abriria outro site.
 */
function safePath(value) {
  if (typeof value !== "string" || !value.startsWith("/")) return FALLBACK_URL;
  try {
    const url = new URL(value, self.location.origin);
    return url.origin === self.location.origin ? url.pathname + url.search + url.hash : FALLBACK_URL;
  } catch {
    return FALLBACK_URL;
  }
}
