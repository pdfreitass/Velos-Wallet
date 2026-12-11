import { PRIVACY_UPDATED } from "@/features/legal/contact";
import { LegalLayout } from "@/features/legal/LegalLayout";
import { PrivacyMailLink } from "@/features/legal/PrivacyMailLink";
import { PRIVACY_RIGHTS_SECTIONS } from "@/features/legal/privacy-rights";
import { PRIVACY_SECTIONS } from "@/features/legal/privacy-sections";

const SECTIONS = [...PRIVACY_SECTIONS, ...PRIVACY_RIGHTS_SECTIONS];

/** /privacidade (spec 014): pública, com ou sem sessão (RN10). */
export function PrivacyPage() {
  return (
    <LegalLayout
      title="Política de privacidade"
      description="O que o Velos Wallet guarda, para quê, com quem e por quanto tempo, e como corrigir, baixar ou apagar seus dados."
      updated={PRIVACY_UPDATED}
      sections={SECTIONS}
      intro={
        <>
          <p>
            O Velos Wallet organiza o dinheiro que você digita. Esta página diz, sem letra miúda, o que guardamos, para
            quê, com quem e por quanto tempo, e como você corrige, leva ou apaga tudo.
          </p>
          <p>
            Em resumo: não vendemos dados, não temos anúncios nem rastreio, e você pode baixar ou apagar tudo sozinho.
            Dúvidas: <PrivacyMailLink />.
          </p>
        </>
      }
    />
  );
}
