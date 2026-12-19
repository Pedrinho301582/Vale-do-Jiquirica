# Build na nuvem — o jogo de verdade sem ter computador

> Jogo: **Vale Simulator** (nome definitivo, 19/12/2026) — gêmeo digital das cidades do Vale do Jiquiriçá.

João, este guia é para você fazer **tudo pelo celular** (Moto G60).
A ideia: o GitHub empresta um computador na nuvem, de graça, que abre
o Unity 6 lá dentro e gera o jogo pronto — o **APK** para instalar no
seu celular e, quando chegar a hora, o **AAB** da Play Store.

Você **não paga nada** neste caminho. As contas são gratuitas:
GitHub (grátis) e Unity Personal (grátis).

> ⚠️ **Regra de ouro:** senha, licença e chave você **nunca** manda no
> chat, nem para mim. Você digita direto nos sites oficiais
> (github.com e unity.com) e guarda nos "secrets" do GitHub, que são
> um cofre. Eu te guio tela por tela, mas quem digita é você.

Tempo total estimado da primeira vez: **1h30 a 2h30**, com calma.
Depois que estiver montado, gerar uma versão nova leva só apertar um
botão e esperar o computador da nuvem trabalhar (uns 15–40 min).

---

## O mapa do caminho (visão geral)

1. Criar conta grátis no GitHub.
2. Criar o repositório (a "pasta" do jogo na nuvem).
3. Subir o projeto (um zip só + um workflow importador).
4. Criar os 3 workflows de build (copiar e colar).
5. Criar conta grátis na Unity.
6. Gerar o arquivo de ativação (.alf) e trocar pela licença (.ulf).
7. Guardar 3 secrets no cofre do GitHub.
8. Apertar o botão do build Android e baixar o APK.
9. Instalar o APK no Moto G60 e jogar o Unity de verdade. 🎮

---

## Passo 1 — Conta no GitHub (5–10 min)

1. No Chrome do celular, abra **github.com** e toque em **Sign up**.
2. Cadastre com seu e-mail e uma senha forte (guarde num lugar seguro).
3. Confirme o código que chega no e-mail.
4. Escolha um nome de usuário simples, ex.: `joaopedro-mutuipe`.

## Passo 2 — Criar o repositório (2 min)

1. Toque no **+** (canto superior) → **New repository**.
2. Nome: `vale-do-jiquirica` (ou outro que você gostar).
3. Marque **Public** (público).
   - Por quê? Em repositório público, o computador da nuvem
     (GitHub Actions) é **grátis e sem limite de minutos**.
   - O preço disso: **qualquer pessoa pode ver o código do jogo**.
     Não vai nenhum dado pessoal seu no projeto — nome do app e
     bundle id são provisórios e públicos por natureza. Senhas e
     licenças ficam no cofre (secrets), nunca no código.
   - Se um dia quiser esconder o código, dá para deixar privado:
     o plano grátis inclui uma cota mensal que dá para alguns
     builds por mês. Começamos público para não travar em limite.
4. Marque **Add a README file** (só para o repositório não nascer vazio).
5. Toque em **Create repository**.

## Passo 3 — Subir o projeto (10–20 min)

O projeto tem dezenas de arquivos em pastas. Subir um por um pelo
celular seria um sofrimento — então preparei um **importador**:

1. Baixe o arquivo **GemeoDigitalValeDoJiquirica-v0.3.1.zip** que eu
   te mandei na conversa (fica nos Downloads do celular).
2. No repositório, toque em **Add file → Upload files**.
3. Escolha o zip nos Downloads e toque em **Commit changes**.
   (É um arquivo só, de menos de 2 MB — o limite do upload pelo
   navegador é 25 MB por arquivo, então está folgado.)
4. Agora crie o importador: **Add file → Create new file**.
5. No campo do nome, digite exatamente:
   `.github/workflows/importar-zip.yml`
   (ao digitar as barras, o GitHub cria as pastas sozinho)
6. Cole o conteúdo do arquivo `importar-zip.yml` — eu te mando ele
   na conversa para você copiar, ou você abre o zip no celular e
   copia de `.github/workflows/importar-zip.yml`.
7. Toque em **Commit changes**.
8. Vá na aba **Actions** → **0 - Importar zip do projeto** →
   **Run workflow** → **Run workflow** de novo para confirmar.
9. Espere 1–2 min. Quando ficar verde ✅, volte na aba **Code**:
   o projeto inteiro vai estar lá (pastas `Assets`, `ProjectSettings`,
   `Packages`...) e o zip terá sumido.

> Por que esse truque? O GitHub não deixa o robô do Actions criar
> arquivos de workflow (é uma trava de segurança dele). Então o
> importador coloca os outros workflows numa pasta `nuvem/workflows/`
> e você cria cada um na mão no passo 4. É chato, mas é uma vez só.

**Plano B** (se um dia tiver acesso a um computador, mesmo emprestado):
descompactar o zip e subir a pasta inteira de uma vez com o
GitHub Desktop dispensa o importador e o passo 4.

## Passo 4 — Criar os 3 workflows de build (10–15 min)

Repita para cada arquivo abaixo:

1. Na aba **Code**, abra `nuvem/workflows/ativacao-licenca.yml`,
   toque no botão de copiar (ou selecione tudo e copie).
2. **Add file → Create new file**, nome:
   `.github/workflows/ativacao-licenca.yml`
3. Cole o conteúdo e toque em **Commit changes**.

Faça o mesmo com:

- `nuvem/workflows/build-android.yml` → `.github/workflows/build-android.yml`
- `nuvem/workflows/build-webgl.yml` → `.github/workflows/build-webgl.yml`

No fim, na aba **Actions** vão aparecer 4 workflows:
**0 - Importar**, **1 - Ativação**, **2 - Build Android** e
**3 - Build WebGL**.

## Passo 5 — Conta na Unity (5–10 min)

1. Abra **unity.com** no Chrome e crie sua conta gratuita
   (o mesmo e-mail do GitHub facilita, mas não é obrigatório).
2. Não precisa baixar nada — sem computador, a conta serve só para
   a licença gratuita **Unity Personal**.
3. Dica da documentação do GameCI: use uma senha **sem caracteres
   especiais** (só letras e números), porque símbolos às vezes
   quebram a ativação automática no build.

## Passo 6 — Ativar a licença gratuita (10–15 min)

A Unity precisa "carimbar" o computador da nuvem uma única vez:

1. No GitHub, aba **Actions** → **1 - Ativação da licença Unity** →
   **Run workflow**. Espere ficar verde (2–5 min).
2. Abra a execução e baixe o artifact **arquivo-de-ativacao-alf**
   (vem um zip; dentro tem um arquivo `.alf` — descompacte pelo
   aplicativo Arquivos do celular).
3. Abra **license.unity3d.com/manual** no Chrome, entre com sua
   conta Unity e envie o arquivo `.alf`.
4. Escolha a licença **Personal** (gratuita) quando perguntar.
5. Baixe o arquivo `.ulf` que o site entrega. Guarde bem: é a sua
   licença. **Não mande esse arquivo para ninguém, nem para mim.**

## Passo 7 — Guardar os 3 secrets no cofre (5–10 min)

1. No repositório: **Settings → Secrets and variables → Actions**.
2. Toque em **New repository secret** e crie, um de cada vez:
   - `UNITY_LICENSE` → o **conteúdo inteiro** do arquivo `.ulf`
     (abra o `.ulf` num editor de texto do celular, selecione tudo,
     copie e cole aqui).
   - `UNITY_EMAIL` → o e-mail da sua conta Unity.
   - `UNITY_PASSWORD` → a senha da sua conta Unity.
3. Depois de colar, o GitHub esconde os valores — nem você consegue
   ver de novo, só substituir. É assim que tem que ser.

## Passo 8 — Gerar o APK (espera de 15–40 min)

1. Aba **Actions** → **2 - Build Android (APK e AAB)** →
   **Run workflow**.
2. Deixe "Gerar também o AAB" **desmarcado** por enquanto e o
   código da versão como está. Confirme em **Run workflow**.
3. O computador da nuvem vai: baixar o Unity 6, importar o projeto,
   compilar para Android (IL2CPP + ARM64, o formato que a Play
   Store exige) e gerar o APK. A primeira vez é a mais demorada.
4. Quando ficar verde ✅, abra a execução e baixe o artifact
   **vale-do-jiquirica-apk** (zip com o `.apk` dentro).

## Passo 9 — Instalar e jogar (5 min)

1. Descompacte o zip baixado e toque no arquivo `.apk`.
2. O Android vai pedir permissão para instalar apps do navegador/
   arquivos ("instalar apps desconhecidos") — autorize só para
   esse aplicativo e só desta vez, se ele perguntar.
3. Instale e abra. Esse é o **Unity 6 de verdade** rodando no seu
   Moto G60, no modo Leve. 🎮
4. Me conta: abriu? Rodou liso? Reconheceu as ruas?

---

## E o AAB da Play Store?

Quando você tiver a conta de desenvolvedor do Google Play
(US$ 25, uma vez só — sem pressa), o mesmo workflow gera o **AAB**
marcando a caixinha "Gerar também o AAB".

Para a loja aceitar, o AAB precisa ser assinado com a **sua chave**
(keystore). Isso é uma etapa futura, que a gente faz junto com
calma: criar a chave, guardar como secrets
(`ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`,
`ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`) e nunca perder
essa chave — ela é a "assinatura" do seu app para sempre.
Sem esses secrets, o AAB sai assinado com chave de teste e serve
só como prova de que o build funciona.

## E o WebGL?

O workflow **3 - Build WebGL** gera o Unity rodando no navegador.
O resultado é uma pasta que precisa ser hospedada (GitHub Pages ou
itch.io, ambos grátis) — não abre direto do arquivo no celular.
É um caminho futuro para mostrar o jogo por link.

## Se der erro ❌

Não se preocupe e não apague nada:

1. Abra a execução vermelha na aba **Actions**.
2. Toque no passo que falhou e tire um **print da tela** com as
   últimas linhas do erro (ou copie o texto).
3. Me manda o print na conversa. Eu leio o erro, corrijo o projeto
   aqui e te mando a versão arrumada — você só sobe o zip novo e
   roda o importador de novo.

Erros mais comuns na primeira vez: secret colado com espaço a mais,
senha da Unity com símbolo especial, ou licença ativada para outra
versão. Todos têm conserto.

## Limites gratuitos (para você ficar tranquilo)

- **Repositório público:** Actions grátis e sem limite de minutos
  nos computadores padrão. Cada build pode rodar até 6 horas —
  o nosso leva bem menos.
- **Artifacts** (os arquivos gerados): ficam guardados por 14 dias
  nos nossos workflows; baixe o APK nesse prazo.
- **Upload pelo navegador:** até 25 MB por arquivo e 100 arquivos
  por vez — nosso zip tem menos de 2 MB.
- **Unity Personal:** gratuita para quem está começando
  (a Unity pede a licença paga só quando a receita do criador
  passa de um valor alto — longe da nossa realidade agora).

## Fontes (conferidas em 18/12/2026)

- GameCI — Builder (inputs `unityVersion`, `targetPlatform`,
  `androidExportType`, keystore, cache): https://game.ci/docs/github/builder/
- GameCI — Ativação da licença Personal (.alf → .ulf → secrets):
  https://github.com/game-ci/documentation/blob/HEAD/versioned_docs/version-2/03-github/02-activation.mdx
- Versões usadas: `game-ci/unity-builder@v6` (atual; mesmos inputs
  da documentação), `game-ci/unity-request-activation-file@v2`,
  `actions/checkout@v4`, `actions/cache@v4`,
  `actions/upload-artifact@v4`.
- GitHub — limite de upload pelo navegador (25 MB/arquivo,
  100 arquivos): https://docs.github.com/en/enterprise-server@3.16/repositories/working-with-files/managing-files/adding-a-file-to-a-repository
