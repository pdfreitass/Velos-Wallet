import { Link } from "react-router";

import { ROUTES } from "@/lib/auth/routes";

import type { LegalSection } from "./LegalLayout";
import { PrivacyMailLink } from "./PrivacyMailLink";

const mail = <PrivacyMailLink />;
const profile = <Link to={ROUTES.profile}>Meu perfil</Link>;

/** Política de privacidade, segunda metade: prazos, navegador, segurança e direitos (spec 014). */
export const PRIVACY_RIGHTS_SECTIONS: readonly LegalSection[] = [
  {
    id: "prazos",
    title: "Por quanto tempo guardamos",
    body: (
      <ul>
        <li>
          <strong>Seus dados:</strong> enquanto a sua conta existir. Encerrou a conta, apagamos na hora (veja abaixo).
        </li>
        <li>
          <strong>Chaves de acesso:</strong> a revogada ou vencida é apagada sozinha depois de 30 dias, na próxima vez
          que você gerar uma chave. Quem encerra a conta tem todas apagadas na hora.
        </li>
        <li>
          <strong>Cópias de segurança:</strong> até 90 dias, cifradas. Depois disso, são apagadas.
        </li>
        <li>
          <strong>Registro de tentativas de senha:</strong> a limpeza automática, que roda a cada tentativa de login no
          app, apaga o que está parado há mais de um dia. Quem encerra a conta tem o seu apagado na hora.
        </li>
        <li>
          <strong>Registros de erro do servidor:</strong> não guardam email, senha nem valores. São descartados por
          tamanho: os mais antigos saem quando passam de 30 MB.
        </li>
        <li>
          <strong>Registros técnicos do login</strong> (do Supabase): pelo prazo de retenção do próprio Supabase.
        </li>
      </ul>
    ),
  },
  {
    id: "navegador",
    title: "Cookies e o que fica no seu navegador",
    body: (
      <>
        <p>
          Só usamos o estritamente necessário. Os cookies de sessão (<code>__Host-velos_at</code> e{" "}
          <code>__Secure-velos_rt</code>) mantêm você conectado; os de fluxo (<code>__Host-velos_pkce</code>,{" "}
          <code>__Host-velos_oauth</code>, <code>__Host-velos_signup</code> e <code>__Secure-velos_pw_reset</code>) duram
          minutos, só durante o login, o cadastro ou a troca de senha. Nenhum deles pode ser lido pelo código da página.
        </p>
        <p>
          No armazenamento do navegador ficam o tema (claro ou escuro), a última conta e a última categoria usadas neste
          aparelho, se você dispensou o convite das notificações e uma marca técnica para recarregar o app depois de uma
          atualização.
        </p>
        <p>Não há cookie de rastreio, de analytics nem de publicidade. Por isso não há aviso de cookies.</p>
      </>
    ),
  },
  {
    id: "seguranca",
    title: "Como protegemos",
    body: (
      <>
        <p>
          Conexão sempre cifrada (HTTPS), senha só em hash, regras no próprio banco que deixam cada pessoa alcançar apenas
          os próprios dados, limite de tentativas de senha e cópias de segurança cifradas.
        </p>
        <p>
          Se acontecer um incidente de segurança que possa trazer risco ou dano relevante a você, avisamos você e a
          Autoridade Nacional de Proteção de Dados (ANPD), como manda o art. 48 da LGPD.
        </p>
      </>
    ),
  },
  {
    id: "direitos",
    title: "Seus direitos e como usá-los",
    body: (
      <>
        <p>A LGPD (art. 18) garante a você, sem custo:</p>
        <ul>
          <li>
            <strong>Confirmar que tratamos seus dados e acessá-los</strong>: em {profile}, “Baixar meus dados”, na hora.
          </li>
          <li>
            <strong>Corrigir</strong>: o nome em {profile}; o resto, nas próprias telas do app.
          </li>
          <li>
            <strong>Pedir anonimização, bloqueio ou eliminação</strong> de dado desnecessário ou tratado fora da lei:
            apague no app ou peça por email.
          </li>
          <li>
            <strong>Portabilidade</strong>: o arquivo JSON tem tudo; o CSV das movimentações abre no Excel.
          </li>
          <li>
            <strong>Eliminação</strong>: em {profile}, “Encerrar a conta”.
          </li>
          <li>
            <strong>Saber com quem compartilhamos</strong>: está na seção “Com quem compartilhamos”, acima.
          </li>
          <li>
            <strong>Não consentir, e saber o que acontece</strong>: o login com Google é o único consentimento pedido. Sem
            ele, você entra com email e senha e usa tudo.
          </li>
          <li>
            <strong>Revogar o consentimento do Google</strong>: crie uma senha em “Esqueci minha senha” e peça por email
            para desligar o Google da sua conta, ou encerre a conta.
          </li>
          <li>
            <strong>Opor-se</strong> a um tratamento feito sem consentimento, se ele descumprir a lei: por email.
          </li>
        </ul>
        <p>
          O que o app não resolve sozinho, peça para {mail}. Respondemos em até 15 dias (art. 19, II, da LGPD). Você
          também pode reclamar à ANPD ou a um órgão de defesa do consumidor (art. 18, §§ 1º e 8º).
        </p>
      </>
    ),
  },
  {
    id: "encerrar",
    title: "Quando você encerra a conta",
    body: (
      <>
        <p>
          Apagamos na hora o seu perfil, contas, categorias, movimentações, metas, aportes, preferências e aparelhos de
          notificação e o seu login, inclusive o vínculo com o Google. Sessões abertas em outros aparelhos deixam de ser
          renovadas e não alcançam mais dado nenhum.
        </p>
        <p>
          Saem junto o registro de tentativas de senha do seu email e as sessões de login. Ficam por um tempo, por limite
          técnico (art. 16 da LGPD): as cópias de segurança cifradas, por até 90 dias, e os registros técnicos do login no
          Supabase, pelo prazo dele. Não dá para desfazer o encerramento.
        </p>
      </>
    ),
  },
  {
    id: "idade",
    title: "Idade mínima",
    body: <p>O Velos Wallet é para maiores de 18 anos.</p>,
  },
  {
    id: "mudancas",
    title: "Mudanças nesta política",
    body: (
      <p>
        Cada versão tem número, data e o que mudou, no topo desta página. Se uma mudança for relevante, avisamos quem tem
        conta antes de ela valer, por email ou no próprio app.
      </p>
    ),
  },
];
