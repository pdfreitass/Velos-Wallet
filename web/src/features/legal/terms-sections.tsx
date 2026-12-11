import { Link } from "react-router";

import { ROUTES } from "@/lib/auth/routes";

import { CONTROLLER_NAME } from "./contact";
import type { LegalSection } from "./LegalLayout";
import { PrivacyMailLink } from "./PrivacyMailLink";

const mail = <PrivacyMailLink />;

/**
 * Termos de uso (spec 014). Contrato de adesão: o que limita direito vem em destaque (CDC, art. 54,
 * § 4º) e nada aqui tira direito que a lei garante (CDC, art. 51).
 */
export const TERMS_SECTIONS: readonly LegalSection[] = [
  {
    id: "o-que-e",
    title: "O que é o Velos Wallet",
    body: (
      <>
        <p>
          Um app gratuito para organizar o seu dinheiro: você registra contas, gastos, receitas e metas, e o app soma,
          compara e mostra. Ele é mantido por {CONTROLLER_NAME}, pessoa física.
        </p>
        <p>
          <strong>
            O Velos não é banco, não movimenta dinheiro, não se conecta à sua conta bancária e não faz recomendação de
            investimento.
          </strong>{" "}
          Os indicadores de mercado (dólar, Selic, inflação) vêm do Banco Central e são só informativos.
        </p>
      </>
    ),
  },
  {
    id: "quem-pode",
    title: "Quem pode usar",
    body: (
      <p>
        <strong>Maiores de 18 anos.</strong> A conta é pessoal: uma pessoa, um login.
      </p>
    ),
  },
  {
    id: "sua-conta",
    title: "Sua conta",
    body: (
      <ul>
        <li>Guarde a sua senha. Ninguém do Velos vai pedi-la por email, mensagem ou telefone.</li>
        <li>Os dados que você registra são seus, e é você quem garante que estão certos.</li>
        <li>Se suspeitar que alguém entrou na sua conta, troque a senha e escreva para {mail}.</li>
      </ul>
    ),
  },
  {
    id: "uso",
    title: "O que não é permitido",
    body: (
      <ul>
        <li>Tentar acessar a conta ou os dados de outra pessoa.</li>
        <li>Tentar burlar os limites de uso, a segurança ou o funcionamento do app.</li>
        <li>Usar robôs para criar contas ou fazer pedidos em massa.</li>
      </ul>
    ),
  },
  {
    id: "preco",
    title: "Preço",
    body: (
      <p>
        O Velos é gratuito. Se um dia houver plano pago, avisaremos com antecedência, e nada será cobrado sem que você
        aceite.
      </p>
    ),
  },
  {
    id: "responsabilidade",
    title: "O que o app faz, e o que ele não faz",
    body: (
      <>
        <p>
          Fazemos o possível para o app funcionar sempre, mas pode haver pausas para manutenção ou falhas. Para ter a sua
          própria cópia, use “Baixar meus dados” em <Link to={ROUTES.profile}>Meu perfil</Link> quando quiser.
        </p>
        <p>
          <strong>
            O Velos organiza as informações que você registra e não confere se elas batem com o seu banco. As decisões
            financeiras continuam sendo suas.
          </strong>
        </p>
        <p>Nada nestes termos tira direitos que a lei garante a você, inclusive os do Código de Defesa do Consumidor.</p>
      </>
    ),
  },
  {
    id: "fim",
    title: "Encerrar a conta, ou o serviço",
    body: (
      <ul>
        <li>
          Você pode encerrar a sua conta quando quiser, em <Link to={ROUTES.profile}>Meu perfil</Link>. O que acontece com
          os dados está na <Link to={ROUTES.privacy}>política de privacidade</Link>.
        </li>
        <li>
          <strong>
            Podemos suspender uma conta usada para atacar o app ou outras pessoas. Avisamos por email, com o motivo, salvo
            quando avisar antes puser outras contas em risco.
          </strong>
        </li>
        <li>Se o Velos for encerrado, avisamos com pelo menos 30 dias, para você baixar os seus dados.</li>
      </ul>
    ),
  },
  {
    id: "privacidade",
    title: "Seus dados",
    body: (
      <p>
        O que fazemos com os seus dados está na <Link to={ROUTES.privacy}>política de privacidade</Link>, que faz parte
        destes termos.
      </p>
    ),
  },
  {
    id: "mudancas",
    title: "Mudanças nestes termos",
    body: (
      <p>
        Cada versão tem número e data no topo da página. Mudança relevante é avisada a quem tem conta antes de valer, por
        email ou no próprio app.
      </p>
    ),
  },
  {
    id: "lei",
    title: "Lei e foro",
    body: (
      <p>
        Valem as leis do Brasil. Qualquer disputa pode ser levada ao foro da cidade onde você mora. Antes disso, fale com a
        gente: {mail}.
      </p>
    ),
  },
];
