/**
 * UUID v4 para a `Idempotency-Key` (spec 021). `crypto.randomUUID` não existe no Safari antes do
 * 15.4 nem em página servida por HTTP fora de localhost (celular testando por IP da rede); sem
 * este recuo, o formulário de lançamento quebrava ao abrir. `getRandomValues` existe em ambos.
 */
export function randomUuid(): string {
  if (typeof crypto.randomUUID === "function") return crypto.randomUUID();

  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40; // versão 4
  bytes[8] = (bytes[8] & 0x3f) | 0x80; // variante RFC 4122
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
