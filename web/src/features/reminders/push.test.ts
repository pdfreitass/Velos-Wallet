import { describe, expect, it } from "vitest";

import { base64UrlToBytes, bytesToBase64Url, detectSupport, isIosDevice, type PushEnvironment } from "./push";

const desktop: PushEnvironment = {
  hasServiceWorker: true,
  hasPushManager: true,
  hasNotification: true,
  isIos: false,
  isStandalone: false,
};

describe("detectSupport", () => {
  it("aceita navegadores com service worker, push e notificações", () => {
    expect(detectSupport(desktop)).toBe("supported");
  });

  it("no iPhone fora da tela de início pede para instalar o app", () => {
    expect(detectSupport({ ...desktop, hasPushManager: false, hasNotification: false, isIos: true })).toBe(
      "ios-needs-install",
    );
  });

  it("no iPhone instalado funciona", () => {
    expect(detectSupport({ ...desktop, isIos: true, isStandalone: true })).toBe("supported");
  });

  it("iPhone antigo, já instalado e sem push, não é suportado", () => {
    expect(detectSupport({ ...desktop, hasPushManager: false, isIos: true, isStandalone: true })).toBe("unsupported");
  });

  it("navegador sem push não é suportado", () => {
    expect(detectSupport({ ...desktop, hasPushManager: false })).toBe("unsupported");
  });
});

describe("isIosDevice", () => {
  it("reconhece iPhone e o iPad que diz ser Mac", () => {
    expect(isIosDevice("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X)", "iPhone", 5)).toBe(true);
    expect(isIosDevice("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)", "MacIntel", 5)).toBe(true);
    expect(isIosDevice("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)", "MacIntel", 0)).toBe(false);
    expect(isIosDevice("Mozilla/5.0 (Linux; Android 14)", "Linux armv8l", 5)).toBe(false);
  });
});

describe("base64url", () => {
  // A chave pública do navegador no exemplo do RFC 8291: 65 bytes, começando por 0x04.
  const key = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";

  it("decodifica a chave VAPID para os bytes que o navegador pede", () => {
    const bytes = base64UrlToBytes(key);
    expect(bytes).toHaveLength(65);
    expect(bytes[0]).toBe(0x04);
  });

  it("ida e volta sem perder nada e sem padding", () => {
    expect(bytesToBase64Url(base64UrlToBytes(key).buffer)).toBe(key);
    expect(bytesToBase64Url(base64UrlToBytes("BTBZMqHH6r4Tts7J_aSIgg").buffer)).toBe("BTBZMqHH6r4Tts7J_aSIgg");
  });
});
