import { LEGAL_UPDATED } from "@/features/legal/contact";
import { LegalLayout } from "@/features/legal/LegalLayout";
import { TERMS_SECTIONS } from "@/features/legal/terms-sections";

/** /termos (spec 014): públicos, com ou sem sessão (RN10). */
export function TermsPage() {
  return (
    <LegalLayout
      title="Termos de uso"
      description="As regras de uso do Velos Wallet: quem pode usar, o que o app faz e não faz, e como encerrar a conta."
      updated={LEGAL_UPDATED}
      sections={TERMS_SECTIONS}
      intro={
        <p>
          As regras para usar o Velos Wallet, em português direto. Ao criar uma conta, você concorda com elas. O que limita
          algum direito seu está em negrito.
        </p>
      }
    />
  );
}
