import { CONTROLLER_NAME } from "./contact";
import type { LegalSection } from "./LegalLayout";
import { PrivacyMailLink } from "./PrivacyMailLink";

const mail = <PrivacyMailLink />;

/**
 * Política de privacidade (spec 014). Cada frase foi conferida contra o código ou o banco: a lista
 * da conferência está no plan.md (CA7). Mudou o app, muda o texto e a versão (RN2, RN9).
 */
export const PRIVACY_SECTIONS: readonly LegalSection[] = [
  {
    id: "responsavel",
    title: "Quem cuida dos seus dados",
    body: (
      <>
        <p>
          O responsável pelos seus dados (o “controlador”, na Lei Geral de Proteção de Dados, a LGPD) é{" "}
          <strong>{CONTROLLER_NAME}</strong>, pessoa física, que criou e mantém o Velos Wallet. Ele também é o
          encarregado pelo tratamento de dados (art. 41 da LGPD).
        </p>
        <p>Contato para qualquer assunto de privacidade: {mail}.</p>
      </>
    ),
  },
  {
    id: "dados",
    title: "Que dados guardamos",
    body: (
      <>
        <ul>
          <li>
            <strong>Cadastro:</strong> nome, email e senha. A senha é guardada só em forma de hash: ninguém, nem nós,
            consegue lê-la. Também ficam as datas de criação da conta, de confirmação do email e do último acesso.
          </li>
          <li>
            <strong>Login com Google, se você escolher:</strong> o identificador da sua conta Google e os dados básicos de
            perfil que o Google envia (nome, email e, se houver, a foto).
          </li>
          <li>
            <strong>O que você digita:</strong> contas (apelido, tipo, saldo inicial e, no cartão, limite e dias de
            fechamento e vencimento), categorias (e o limite de gasto por mês, se você definir um), movimentações (valor, data, tipo, conta, categoria, descrição e
            parcelas), metas e aportes.
          </li>
          <li>
            <strong>Importação de extrato:</strong> o arquivo é lido na hora e não é guardado. Ficam só as movimentações
            que você confirmar.
          </li>
          <li>
            <strong>Notificações, se você ligar:</strong> quais avisos estão ligados, o horário e a data do último envio
            de cada um e, para cada aparelho, o endereço de entrega e as chaves de cifra que o navegador cria. O alerta
            de gastos compara, na hora, as despesas do mês com a média dos 3 meses anteriores; dessa conta só fica
            guardada a data em que o alerta saiu. Os resumos da semana e do mês só conferem, na hora, se houve receita ou
            despesa no período; fica guardada só a data em que cada um saiu. Os avisos de metas olham, na hora, o progresso, o prazo e a data do
            último aporte das suas metas; fica guardado só qual aviso saiu para cada meta e em que dia. Isso vai na
            exportação dos seus dados e é apagado junto com a meta. Os avisos de limite comparam, na hora, as despesas do
            mês com o limite de cada categoria; fica guardado só qual aviso saiu para cada categoria, em que mês e em que
            dia. Isso também vai na exportação e é apagado junto com a categoria; o dos meses passados é apagado quando
            sai um aviso novo.
          </li>
          <li>
            <strong>Tela Assinaturas:</strong> quando você a abre, o app procura, nas suas despesas dos últimos 6 meses,
            as que se repetem com o mesmo nome e quase o mesmo valor. A conta é feita na hora, só para mostrar a você, e
            o resultado não é guardado.
          </li>
          <li>
            <strong>Limites de gasto:</strong> o app compara, na hora, as despesas do mês com o limite de cada categoria e
            mostra a média dos 3 meses anteriores como sugestão. Dessa conta, fica guardado só o limite que você salvar.
          </li>
          <li>
            <strong>Contas fixas, se você cadastrar:</strong> nome, tipo, valor, dia do mês, conta, categoria, o mês em que
            começa e se está pausada. Em cada mês, fica guardado se você a pulou ou qual movimentação é a dela. Para
            perguntar “É este?”, o app compara, na hora, o nome e o valor com as suas movimentações recentes; dessa conta
            só fica guardada a ligação que você confirmar. Tudo isso vai na exportação dos seus dados e é apagado quando
            você exclui a conta fixa, a conta bancária dela ou o seu cadastro.
          </li>
          <li>
            <strong>Chaves de acesso, se você gerar:</strong> o nome que você deu, os 4 últimos caracteres, a validade e
            as datas de criação, de revogação e do último uso. Da chave em si guardamos só um resumo criptográfico
            (hash), que não serve para entrar. Quem tiver a chave lê suas contas, categorias e movimentações e lança
            movimentações novas em seu nome; o assistente que você ligar a ela é escolha sua e segue as próprias regras.
          </li>
          <li>
            <strong>Segurança:</strong> um resumo criptográfico (hash) do email, com a contagem de senhas erradas, para
            bloquear quem tenta adivinhar senhas.
          </li>
          <li>
            <strong>Endereço IP:</strong> o servidor o usa na hora para limitar pedidos repetidos. Fica só na memória e
            não é gravado em registro nosso. O Supabase o anota nos registros técnicos do login, e a Cloudflare o vê
            quando a verificação anti-robô está ligada.
          </li>
        </ul>
        <p>
          Não pedimos CPF, endereço, telefone nem acesso ao seu banco. O Velos não se conecta a banco nem lê extrato real:
          tudo é digitado ou importado por você.
        </p>
        <p>
          <strong>Cuidado com a descrição.</strong> Ela é texto livre. Evite anotar ali informação sensível, como de
          saúde: ela fica guardada como qualquer outro dado seu.
        </p>
      </>
    ),
  },
  {
    id: "finalidades",
    title: "Para que usamos, e com que base na lei",
    body: (
      <ul>
        <li>
          <strong>Fazer o app funcionar</strong> (guardar e mostrar seus dados, entrar na conta, enviar os emails de
          confirmação e de troca de senha, enviar as notificações que você ligar): execução de contrato (art. 7º, V, da
          LGPD).
        </li>
        <li>
          <strong>Segurança</strong> (bloqueio de tentativas, limite de pedidos, registros de erro do servidor e cópias de
          segurança): legítimo interesse (art. 7º, IX), para proteger a sua conta e o serviço.
        </li>
        <li>
          <strong>Login com Google:</strong> consentimento (art. 7º, I). É opcional: dá para usar o app inteiro com email
          e senha, sem prejuízo nenhum.
        </li>
        <li>
          <strong>O que não fazemos:</strong> não vendemos nem alugamos dados, não mostramos anúncios, não usamos
          analytics nem rastreio, não montamos perfil de consumo para anúncios nem para terceiros (as comparações com a
          sua própria média e a busca por despesas que se repetem servem só para mostrar a você) e não usamos seus dados
          para treinar inteligência artificial.
        </li>
      </ul>
    ),
  },
  {
    id: "compartilhamento",
    title: "Com quem compartilhamos",
    body: (
      <>
        <p>Só com quem é necessário para o app funcionar, cada um para uma coisa:</p>
        <ul>
          <li>
            <strong>Supabase</strong>: banco de dados e login. Em São Paulo, Brasil.
          </li>
          <li>
            <strong>Hostinger</strong>: o servidor onde o app roda. Em Campinas (SP), Brasil.
          </li>
          <li>
            <strong>Resend</strong>: envia os emails de confirmação e de troca de senha. Recebe só o seu email e o link.
          </li>
          <li>
            <strong>Google</strong>: só se você escolher “Continuar com Google”. Fora do Brasil.
          </li>
          <li>
            <strong>GitHub</strong>: guarda a cópia de segurança diária do banco, cifrada antes de sair do servidor. Fora
            do Brasil.
          </li>
          <li>
            <strong>Serviço de notificações do seu navegador</strong> (Google, Mozilla, Apple ou Microsoft, conforme o
            navegador): só se você ligar as notificações. Recebe a notificação cifrada, sem conseguir ler o que ela diz.
            Em geral fora do Brasil.
          </li>
          <li>
            <strong>Cloudflare</strong>: quando a verificação anti-robô (Turnstile) estiver ligada, ela aparece ao entrar,
            criar conta, recuperar a senha e encerrar a conta, e o seu navegador fala direto com a Cloudflare. Fora do
            Brasil.
          </li>
        </ul>
        <p>
          Supabase, Hostinger, Resend, GitHub e Cloudflare são operadores (art. 5º, VII, da LGPD): tratam os dados em
          nome do Velos, segundo as instruções do controlador e só para o que está escrito acima (art. 39). O controlador
          responde a você pelo tratamento; o operador responde junto quando descumpre a lei ou essas instruções (art. 42).
          O Google, no login, e o serviço de notificações do navegador são escolhas suas e seguem as próprias políticas.
        </p>
        <p>
          O servidor também consulta indicadores públicos no Banco Central (dólar, Selic, inflação). Nenhum dado seu vai
          junto. Fora isso, só entregamos dados a uma autoridade quando a lei obrigar.
        </p>
      </>
    ),
  },
  {
    id: "internacional",
    title: "Dados que saem do Brasil",
    body: (
      <p>
        Google, GitHub, o serviço de notificações do navegador e a Cloudflare ficam fora do Brasil (art. 33 da LGPD). A
        cópia de segurança é cifrada (GPG, AES-256) antes de sair do servidor: o GitHub guarda só o arquivo cifrado, por
        até 90 dias, e não tem a chave. As notificações também saem cifradas. O Google só entra se você escolher entrar
        com ele.
      </p>
    ),
  },
];
