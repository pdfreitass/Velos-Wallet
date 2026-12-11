import { PRIVACY_EMAIL } from "./contact";

/** O canal do titular (LGPD art. 18 e 41), o mesmo em todo lugar que o cita. */
export function PrivacyMailLink() {
  return (
    <a href={`mailto:${PRIVACY_EMAIL}`} className="underline underline-offset-4">
      {PRIVACY_EMAIL}
    </a>
  );
}
