/**
 * Web Push no navegador (spec 018). No iPhone só funciona com o app instalado na tela de início
 * (iOS 16.4+), e a permissão só pode ser pedida a partir de um toque: `requestPermission` tem de ser
 * a PRIMEIRA coisa do clique, antes de qualquer `await`.
 */

export type PushSupport = "supported" | "ios-needs-install" | "unsupported";

export type PushEnvironment = {
  hasServiceWorker: boolean;
  hasPushManager: boolean;
  hasNotification: boolean;
  isIos: boolean;
  isStandalone: boolean;
};

export type DeviceKeys = { endpoint: string; p256dh: string; auth: string };

export function detectSupport(env: PushEnvironment): PushSupport {
  if (env.hasServiceWorker && env.hasPushManager && env.hasNotification) return "supported";
  // No Safari do iPhone, fora da tela de início, o PushManager nem existe.
  if (env.isIos && !env.isStandalone) return "ios-needs-install";
  return "unsupported";
}

export function isIosDevice(userAgent: string, platform: string, maxTouchPoints: number): boolean {
  // O iPad com iPadOS 13+ diz que é um Mac; o toque denuncia.
  return /iPad|iPhone|iPod/.test(userAgent) || (platform === "MacIntel" && maxTouchPoints > 1);
}

export function currentEnvironment(): PushEnvironment {
  const nav = navigator as Navigator & { standalone?: boolean };
  return {
    hasServiceWorker: "serviceWorker" in navigator,
    hasPushManager: "PushManager" in window,
    hasNotification: "Notification" in window,
    isIos: isIosDevice(navigator.userAgent, navigator.platform, navigator.maxTouchPoints),
    isStandalone: window.matchMedia("(display-mode: standalone)").matches || nav.standalone === true,
  };
}

/** A chave pública VAPID (base64url) no formato que o `pushManager.subscribe` aceita. */
export function base64UrlToBytes(value: string): Uint8Array<ArrayBuffer> {
  const base64 = value.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(value.length / 4) * 4, "=");
  const binary = atob(base64);
  const bytes = new Uint8Array(new ArrayBuffer(binary.length));
  for (let index = 0; index < binary.length; index++) bytes[index] = binary.charCodeAt(index);
  return bytes;
}

export function bytesToBase64Url(buffer: ArrayBuffer): string {
  let binary = "";
  for (const byte of new Uint8Array(buffer)) binary += String.fromCharCode(byte);
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

export function toDeviceKeys(subscription: PushSubscription): DeviceKeys {
  const p256dh = subscription.getKey("p256dh");
  const auth = subscription.getKey("auth");
  if (!p256dh || !auth) throw new Error("Inscrição de push sem chaves.");
  return { endpoint: subscription.endpoint, p256dh: bytesToBase64Url(p256dh), auth: bytesToBase64Url(auth) };
}

async function registration(): Promise<ServiceWorkerRegistration> {
  // Em produção o main.tsx já registou; em dev não há registo, e este garante um. Sempre o `ready`:
  // um worker ainda a instalar recusa o subscribe ("no active service worker").
  if (!(await navigator.serviceWorker.getRegistration())) await navigator.serviceWorker.register("/sw.js");
  return navigator.serviceWorker.ready;
}

/** A inscrição deste navegador, se houver. Nunca pede permissão. */
export async function currentSubscription(): Promise<PushSubscription | null> {
  if (!("serviceWorker" in navigator)) return null;
  const existing = await navigator.serviceWorker.getRegistration();
  return existing ? existing.pushManager.getSubscription() : null;
}

/** Inscreve com a chave do servidor. Uma inscrição feita com outra chave (trocada) é refeita. */
export async function subscribe(publicKey: string): Promise<PushSubscription> {
  const reg = await registration();
  const key = base64UrlToBytes(publicKey);
  const existing = await reg.pushManager.getSubscription();
  if (existing) {
    const current = existing.options.applicationServerKey;
    if (current && bytesToBase64Url(current) === bytesToBase64Url(key.buffer)) return existing;
    await existing.unsubscribe();
  }
  return reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key });
}
