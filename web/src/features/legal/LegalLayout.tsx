import type { ReactNode } from "react";
import { ArrowLeft } from "lucide-react";
import type { MouseEvent } from "react";
import { Link, useNavigate } from "react-router";

import { VelosMark } from "@/components/brand/VelosMark";
import { ThemeToggle } from "@/components/shared/ThemeToggle";
import { ROUTES } from "@/lib/auth/routes";

export type LegalSection = { id: string; title: string; body: ReactNode };

/**
 * Casca das páginas legais (spec 014): públicas, abrem com ou sem sessão (RN10). Título, versão e
 * data (RN9), sumário navegável e as seções. Lidas em 375 px, nos dois temas.
 */
export function LegalLayout({
  title,
  description,
  updated,
  intro,
  sections,
}: {
  title: string;
  description: string;
  updated: string;
  intro: ReactNode;
  sections: readonly LegalSection[];
}) {
  const navigate = useNavigate();

  // "Voltar" leva à tela de onde a pessoa veio (o cadastro preenchido, o perfil); aberta direto,
  // leva ao início, que manda quem tem sessão para o painel.
  function goBack(event: MouseEvent<HTMLAnchorElement>) {
    if (((window.history.state as { idx?: number } | null)?.idx ?? 0) > 0) {
      event.preventDefault();
      void navigate(-1);
    }
  }

  return (
    <div className="min-h-dvh">
      <a
        href="#conteudo"
        className="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:rounded-md focus:bg-background focus:px-3 focus:py-2"
      >
        Pular para o conteúdo
      </a>
      <header className="border-b border-border">
        <div className="mx-auto flex max-w-3xl items-center justify-between gap-3 px-4 py-2 sm:px-6">
          <Link to="/" className="flex min-h-11 items-center gap-2 rounded-md font-semibold tracking-tight">
            <VelosMark className="h-7 w-auto" />
            Velos Wallet
          </Link>
          <ThemeToggle iconOnly ghost />
        </div>
      </header>

      <main id="conteudo" tabIndex={-1} className="mx-auto max-w-3xl space-y-8 px-4 py-8 outline-none sm:px-6 sm:py-12">
        <title>{`${title} · Velos Wallet`}</title>
        <meta name="description" content={description} />
        <Link
          to="/"
          onClick={goBack}
          className="inline-flex min-h-11 items-center gap-2 rounded-md text-sm font-medium text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" aria-hidden="true" />
          Voltar
        </Link>

        <div className="space-y-3">
          <h1 className="text-3xl font-semibold tracking-tight text-balance">{title}</h1>
          <p className="text-sm text-muted-foreground">{updated}</p>
          <div className="space-y-3 text-base leading-relaxed">{intro}</div>
        </div>

        <nav aria-label="Sumário" className="rounded-xl border border-border bg-card p-5">
          <h2 className="mb-3 text-sm font-semibold">Nesta página</h2>
          <ol className="list-decimal space-y-1.5 pl-5 text-sm">
            {sections.map((section) => (
              <li key={section.id}>
                <a href={`#${section.id}`} className="underline-offset-4 hover:underline">
                  {section.title}
                </a>
              </li>
            ))}
          </ol>
        </nav>

        {sections.map((section, index) => (
          <section key={section.id} id={section.id} aria-labelledby={`${section.id}-titulo`} className="scroll-mt-6 space-y-3">
            <h2 id={`${section.id}-titulo`} className="text-xl font-semibold tracking-tight">
              {index + 1}. {section.title}
            </h2>
            <div className="legal-body space-y-3 text-base leading-relaxed [&_li]:pl-1 [&_strong]:font-semibold [&_ul]:list-disc [&_ul]:space-y-2 [&_ul]:pl-5 [&_a]:underline [&_a]:underline-offset-4">
              {section.body}
            </div>
          </section>
        ))}

        <footer className="flex flex-wrap gap-x-6 gap-y-2 border-t border-border pt-6 text-sm">
          <Link to={ROUTES.privacy} className="min-h-11 content-center underline-offset-4 hover:underline">
            Política de privacidade
          </Link>
          <Link to={ROUTES.terms} className="min-h-11 content-center underline-offset-4 hover:underline">
            Termos de uso
          </Link>
        </footer>
      </main>
    </div>
  );
}
