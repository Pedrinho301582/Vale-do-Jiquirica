# Vale Simulador: O Centenário Mutuipense — Unity 6 (v0.6)

## O que mudou na v0.6 — régua Rodobus Simulador (19/12/2026)

O João definiu: igual ou melhor que o Rodobus Simulador. Entrou o
**modo dirigir o ônibus urbano** (volante arrastável, pedais,
velocímetro, câmera interna no banco do motorista e externa, porta
que abre parado, buzina; PC: WASD, V/P/H/G), **ônibus urbano
detalhado** com letreiro de destino/linha, porta dupla, catraca,
corrimãos e passageiros circulando e parando nos pontos em todas as
qualidades, **semáforos funcionais** nos cruzamentos principais
(o tráfego freia no vermelho), **pedestres** andando nas calçadas
das ruas reais e o **botão Acenar** (braço acenando na tela; perto
do carro 360°, o jogo avisa que ele passou filmando). Sem colisão
ainda — documentado no REALISMO.md.

**Vale Simulador** é um gêmeo digital "como na vida real" das cidades de **Mutuípe, Amargosa,
Jiquiriçá, Laje e Ubaíra** (Vale do Jiquiriçá, BA), feito para o João —
que mora nas Traíras, em Mutuípe, e sonha em aparecer no Google Maps
quando o carro do Street View passar. Aqui dentro, o carro já passa:
ele circula pelas ruas de verdade da cidade, com a câmera 360° no teto.
Se ele chegar perto de você, o jogo avisa: **acene!** 👋

Roda no **computador e no celular** (Android), com controles dos dois.

## O que mudou na v0.5 — salto visual "como na vida real" (19/12/2026)

O João testou o APK da v0.4 no Moto G60 e foi sincero: "o jogo tá
todo horrível — tudo". Diagnóstico: o repositório não tinha
ProjectSettings/GraphicsSettings, então o build na nuvem saiu com
defaults — cor Gamma lavada, céu procedural sujeito a stripping
(céu chapado), variante de névoa removível, 720p sem antialiasing e
nenhum tone mapping. A v0.5 corrige a causa raiz: cor Linear,
shaders garantidos no build (Always Included + fog manual), céu
próprio com gradiente/sol/estrelas, grade ACES + saturação nos
shaders, sol e ambiente calibrados para Linear pela hora real da
Bahia, Leve em 810p com MSAA 2x e sombras suaves. Junto: cidade
muito mais densa e detalhada (casas coloridas perto da calçada,
muro na linha da calçada, comércio com vitrine, placas de rua com
nome real e placas de PARE, postes na calçada com fiação, árvores
e arbustos em camadas, mais carros e motos estacionados), asfalto
novo no miolo urbano e nas vias principais (paralelepípedo só em
residencial menor), sinalização brasileira, terreno pintado com
roças em retalhos e rio com margem, carros com sombra de contato
e vidro escuro. Logo realista nova (sem Street View, pedido do
João) aplicada ao build. Honestidade: ainda é geometria
procedural — longe de fotogrametria/"vida real"; falta conferir
no aparelho (FPS, cores) e as posições das escolas seguem
provisórias até o João confirmar.

## O que mudou na v0.4 — "a vida real dentro do jogo" (19/12/2026)

Pedido do João: carros reais, ônibus escolares da prefeitura e
aplicativos dentro do celular do jogo. Lançamento gratuito marcado
para **25/12/2026 (Natal)** — APK/link compartilhável, sem loja paga.
Direção de arte (esclarecimento dele): o Street View é só guia do
**estilo geral** das ruas de Mutuípe; tudo é **modelado manualmente
por código próprio** — nenhuma imagem do Google baixada/embutida,
nenhuma fachada específica copiada. Nomes e posições vêm do
OpenStreetMap/dados abertos e das informações do João.

- **Carros bem mais detalhados** (procedurais, sem marcas): carroceria
  em camadas com para-lamas arredondados, vidros transparentes com
  **interior e motorista** visíveis, rodas com sulcos/aro de 5 raios/
  disco de freio, faróis com projetores e luz diurna, grade cromada,
  placas genéricas, maçanetas, espelhos, limpadores, escapamento,
  antena; hatch, sedã, picape, SUV, van, ônibus e **moto nova com
  piloto de capacete** circulando e inclinando nas curvas. Cores
  brasileiras, meshes compartilhadas, modo Leve leve no Moto G60.
- **Ônibus escolar da prefeitura**: amarelo escolar com letreiro
  lateral "PREFEITURA DE <CIDADE>" + "ESCOLAR" (fonte bitmap própria
  em código, sem brasão/logo), interior com bancos e motorista.
  Circula preferindo as escolas, **para perto da escola por ~7 s com
  a porta abrindo e luzes âmbar piscando**, depois segue para a
  próxima. 1 por cidade (2 na qualidade Alta).
- **As três escolas de Mutuípe** pedidas pelo João, com letreiro,
  muro, portão e quadra: **Escola Anísio Teixeira** (Rua Santo
  Antônio, bairro Santo Antônio), **Escola Lídio Santos** (Rua Joana
  Angélica, 32, Centro) e **Centro Educacional Ana Lúcia
  Magalhães** (Rua Dr. Alberto Mota, Centro). Honestidade: nenhuma
  das três consta no OpenStreetMap (conferido no Nominatim/Overpass
  em 19/12/2026); os endereços são reais (fontes públicas), mas as
  **posições no jogo são provisórias/aproximadas**, a confirmar com
  foto/GPS do João. O ônibus escolar para perto das três.
- **Celular dentro do jogo** (`PhoneHud.cs`, botão "Celular" ou tecla
  C): apps próprios, sem marcas reais — **Mapa** (ruas reais da
  cidade, posição/direção, escolas, norte, zoom), **Câmera** (foto
  de verdade salva na pasta do jogo), **Mensagens** (avisos do carro
  360° e do ônibus escolar), **Relógio/Clima** (hora real da Bahia),
  **Rádio** (estações fictícias locais com música gerada em código),
  **Cidades** (agenda das 5, tocar viaja) e **Ajustes** (qualidade
  Leve/Normal/Alta, voar/andar).
- **Toque de Natal**: em dezembro (data real), árvore com luzinhas
  piscando perto da praça/centro.

Verificação da v0.4: scripts C# compilados fora do editor com
`mcs` + stubs (zero erros/warnings); prévia web testada em Chrome
headless (celular e PC, zero erros de console). **Ainda não testado
dentro do editor Unity** — o primeiro Play/build continua sendo um
teste. Limitações: interior/motorista simples, foto não vai direto
para a galeria do Android, rádio procedural sem voz, posições das
três escolas provisórias.

## O que mudou na v0.3 — "gráficos igual da vida real"

- **Relevo de verdade (SRTM)**: cada cidade tem sua grade de elevação
  (25×25, raio de 3 km, em `Assets/StreamingAssets/Elevation/`). O
  terreno tem morros pintados por declive/altura (pasto verde, pasto
  seco, mata, terra, rocha) e **ruas, casas, carros, POIs e o jogador
  sobem e descem as ladeiras** junto com o chão.
- **Texturas PBR reais (ambientCG, CC0)**: asfalto, paralelepípedo,
  terra, concreto, reboco, telha cerâmica, grama e casca de árvore —
  albedo + normal map + roughness, com um shader surface próprio
  (`GemeoDigital/VertexColorPBR`, iluminação Standard do Built-in RP).
- **Ruas como as daqui**: asfalto novo nas vias principais e avenidas;
  **paralelepípedo claro gasto** nas ruas residenciais menores; terra
  nas estradas de chão; calçada de concreto com sarjeta nas vias
  pavimentadas largas; faixa central tracejada gasta, linhas de bordo
  e faixas de pedestre nos cruzamentos.
- **Casas detalhadas**: beiral, cumeeira, calha com cano de descida,
  esquadrias com profundidade e soleira, porta, muro com chapim,
  portão vazado com luminária nos pilares, caixa d'água azul, antena
  de TV, parabólica, ar-condicionado, varanda, venezianas e cores
  fortes (amarelo, azul, verde, rosa...) em parte das casas. Perto do
  centro e nas vias principais aparecem **prédios mistos** de 1–2
  andares com laje/marquise e térreo comercial aberto (vão escuro,
  vitrine, toldo e placa genérica — nenhum letreiro copiado).
- **Lugares nomeados tipados com letreiro do nome real** (do
  OpenStreetMap): igreja com torre, sino e cruz; escola com muro e
  quadra; farmácia com cruz verde; restaurante/loja com toldo e
  vitrine; hospital/posto de saúde com cruz verde e marquise;
  prefeitura com colunas, frontão e bandeira; praça com coreto,
  bancos e postes; posto de combustível com cobertura e bombas;
  campo/estádio com linhas e traves; mercado com arcada; hotel.
- **Postes com fiação densa** cruzando as ruas (catenária simples,
  transformador, braço de luz), **árvores** com tronco texturizado,
  galhos e copa em camadas, **palmeiras/coqueiros**, arbustos e
  **capim em tufos** (alphaTest).
- **Carros** com pintura brilhante que reflete o céu, vidro reflexivo,
  luz de freio e setas piscando nos carros em movimento, faróis e
  lanternas que acendem à noite, e **carros estacionados** encostados
  na calçada (branco/prata predominando, picape colorida).
- **Céu de verdade**: skybox procedural, sol com **sombras suaves**
  seguindo a hora real da Bahia e acompanhando o jogador, cúmulos
  grandes, névoa de horizonte, ambiente trilight, ReflectionProbe
  (reflexos nos carros/vidros), câmera HDR (Normal/Alta) e
  **entardecer dourado**; à noite, janelas, postes e faróis acendem.
- **Três qualidades — Leve / Normal / Alta** (botão no HUD, escolha
  salva): resolução, sombras, distância de visão/névoa e quantidades
  de carros, casas, árvores e capim. **Leve é o padrão no Android**
  (pensado para o Moto G60 do João).

Continua valendo da v0.1: as cinco cidades a partir de dados reais do
OpenStreetMap (traçado real das ruas, rio Jiquiriçá, construções
extrudadas), tráfego pela mão direita sobre a rede de ruas reais com
o carro do Street View circulando devagar, andar/voar em primeira
pessoa, HUD com coordenadas, hora da Bahia e lugar nomeado próximo.

## Como abrir no Unity 6

1. Instale o **Unity Hub** e, por ele, o **Unity 6** (6000.0 ou mais
   novo; o projeto foi gerado mirando o 6000.0.23f1). A licença
   **Personal é gratuita** para uso pessoal.
2. No Unity Hub: **Add project from disk** e escolha a pasta
   `GemeoDigitalValeDoJiquirica` (a que contém `Assets`, `Packages`
   e `ProjectSettings`).
3. Abra o projeto. Na primeira vez o Unity cria a pasta `Library`
   (demora um pouco) e importa as texturas de `Assets/Resources/`.
4. Confira em **Edit → Project Settings → Player → Other Settings →
   Active Input Handling** se está em **Input Manager (Old)** ou
   **Both** (o jogo usa o Input clássico, igual no PC e no celular).
5. Não precisa de cena pronta: o jogo se monta sozinho ao apertar
   **Play**, mesmo numa cena vazia. Para salvar uma cena (necessário
   para build), **File → New Scene**, salve como
   `Assets/Scenes/Main.unity` e aperte Play.
6. Aperte **Play** e você começa em Mutuípe. Clique na tela para o
   mouse capturar a câmera (Esc solta). Teclas 1–5 trocam de cidade.
7. Recomendado uma vez: **Edit → Project Settings → Graphics →
   Always Included Shaders** e adicione `Skybox/Procedural` (garante
   o céu procedural no build; sem isso o jogo usa cor de fundo +
   nuvens, sem quebrar). Os shaders próprios já ficam em
   `Assets/Resources/Shaders/`, o que os mantém no build.
8. **Se aparecer erro vermelho no Console, copie a mensagem inteira
   e mande para o Muse** — é rápido de corrigir (ver limitações).

## Controles

**Computador**

| Tecla | Ação |
|---|---|
| W A S D / setas | andar (seguindo o relevo) |
| Mouse (clique captura, Esc solta) | olhar |
| F | alternar voar / andar |
| Q / E ou Ctrl / Espaço | descer / subir (voando) |
| Shift | acelerar |
| 1 – 5 | ir para Mutuípe, Amargosa, Jiquiriçá, Laje, Ubaíra |

**Celular (Android)**

- **Joystick virtual** no canto inferior esquerdo: mover.
- **Arrastar na tela**: olhar ao redor.
- **Botões no topo**: trocar de cidade.
- **Botões na lateral**: Voar/Andar, Subir, Descer (voando), Rápido e
  **Qualidade: Leve/Normal/Alta** (trocar recarrega a cidade com as
  novas quantidades e salva a escolha).

## Qualidades e performance no Moto G60

Alvo: **30 fps estáveis no Leve** no Moto G60 (Snapdragon 732G,
Adreno 618, tela 1080p).

| | Leve (padrão Android) | Normal | Alta |
|---|---|---|---|
| Resolução (celular) | 720p | 900p | nativa |
| FPS alvo | 30 | 60 | 60 |
| Sombras | suaves, 90 m, mapa médio, 1 cascata | 160 m, mapa alto, 2 cascatas | 260 m, mapa máximo, 4 cascatas |
| Anti-aliasing / HDR | desligado / desligado | 2x / ligado | 4x / ligado |
| Visão + névoa | ~4,2 km | ~8 km | ~12 km |
| Carros de tráfego | 12 + Street View | 22 + 1 | 34 + 1 |
| Casas geradas (máx.) | 420 | 650 | 900 |
| Carros estacionados | 34 | 75 | 130 |
| Árvores / capim | ~440 / 1.400 tufos | ~860 / 3.800 | ~1.500 / 8.000 |
| Postes com fiação | 200 | 340 | 520 |

Decisão do Leve: **sombra ligada, mas curta e barata** (90 m, mapa
1024, 1 cascata) em vez de desligada — a sombra é o que mais dá
sensação de "vida real" na rua, e em 720p o Adreno 618 aguenta.
Se no seu aparelho pesar, o primeiro suspeito é voar alto sobre
Amargosa (a cidade com mais dados); fique no Leve.

Outras escolhas de performance: só a cidade atual na memória; meshes
combinadas por material em células (culling do que está longe);
~15 materiais compartilhados; sem física pesada nem pós-processamento.

## Como gerar o jogo para Windows e Android

**Windows**

1. Salve a cena `Assets/Scenes/Main.unity` (passo 5 acima).
2. **File → Build Settings** (Unity 6: **Build Profiles**) →
   plataforma **Windows** → **Add Open Scenes**.
3. **Build** e escolha uma pasta. Rode o `.exe` gerado.

**Android (celular)**

1. No Unity Hub, instale o módulo **Android Build Support** (com
   SDK/NDK) na sua versão do Unity 6.
2. **Build Profiles → Android → Switch Platform**, adicione a cena
   `Main`.
3. Em **Player Settings**: nome do jogo, pacote
   (ex.: `com.joao.gemeodigital`), orientação **Landscape**.
   Ou rode o menu **Vale Simulador → Configurar para as lojas**
   (ver seção das lojas).
4. **Build** gera o `.apk` para testar no Moto G60 (copie e instale,
   permitindo fontes desconhecidas se o Android pedir), ou conecte o
   celular por USB com depuração ativada e use **Build And Run**.
   Para a Play Store o formato é **AAB** (o menu das lojas já liga).

## Decisão de pipeline: Built-in RP (e a migração URP futura)

A v0.3 mantém o **Built-in Render Pipeline bem configurado** — shader
surface PBR próprio (Standard lighting, sombras de verdade), skybox
procedural, ambiente trilight, ReflectionProbe, fog e HDR. Motivo:
migrar para **URP sem um editor do Unity para validar** arriscaria o
primeiro Play (shader que não compila, material rosa, cena escura) e
o ganho visual imediato seria pequeno, porque o gargalo aqui é
geometria/textura/luz, não o pipeline.

Quando houver editor para testar, a migração URP é o próximo passo:
1. Instale o pacote **Universal RP** pelo Package Manager e crie um
   **URP Asset** (com Renderer) em `Assets/Settings`.
2. **Project Settings → Graphics → Scriptable Render Pipeline
   Settings** = o URP Asset; confira sombras (distância/cascatas)
   e HDR no asset.
3. Reescreva `VertexColorPBR`/`FoliageCutout` como shaders URP
   (Shader Graph ou HLSL com `UniversalFragmentPBR`) mantendo as
   mesmas propriedades (`_MainTex`, `_BumpMap`, `_RoughMap`,
   `_Glossiness`, `_Metallic`, cor por vértice, `_GemeoNightFactor`).
4. Troque o skybox procedural do Built-in por um skybox URP
   (ex.: `Skybox/Procedural` não existe no URP; use gradiente próprio
   ou um HDRI livre) e confira o ReflectionProbe e a névoa.
5. Teste Play nas três qualidades no PC e no Moto G60 antes de
   apagar o caminho Built-in. Só então considere pós-processamento
   (bloom leve, tonemapping ACES) — com cuidado no celular.

## Dados reais e licenças

| Cidade | Ruas | Construções reais | Águas | Lugares nomeados | Altitude do centro (SRTM) |
|---|---:|---:|---:|---:|---:|
| Mutuípe | 269 | 4 | 1 | 2 | ~237 m |
| Amargosa | 826 | 235 | 8 | 41 | ~389 m |
| Jiquiriçá | 198 | 1 | 6 | 2 | ~339 m |
| Laje | 159 | 1 | 4 | 13 | ~187 m |
| Ubaíra | 305 | 7 | 8 | 7 | ~360 m |

- **Mapa**: © OpenStreetMap contributors, licença **ODbL**
  (https://www.openstreetmap.org/copyright), via Overpass API
  (raio urbano de 2–3 km por cidade).
- **Relevo**: grade SRTM 25×25 por cidade (raio 3 km), alturas
  relativas ao centro da cidade, linhas sul→norte. SRTM é dado
  público da NASA/USGS.
- **Texturas**: **ambientCG**, licença **CC0 1.0** (domínio público,
  sem exigência de crédito — creditamos mesmo assim):
  `asphalt`=Asphalt031, `concrete`=Concrete034,
  `tiles`=RoofingTiles006, `plaster`=Plaster001, `grass`=Grass005,
  `dirt`=Ground106, `bark`=Bark001, `cobble`=PavingStones070
  (sufixo N = normal map, R = roughness). Ficam em
  `Assets/Resources/Textures/` com `.meta` corretos (normal map com
  sRGB desligado etc.).
- **Nenhuma imagem do Google Street View é usada** — os termos do
  Google proíbem derivar obra das imagens. O visual é estilo
  genérico do interior baiano (cores, telha, muro, caixa d'água)
  com textura livre. O carro com câmera 360° é genérico, sem marca.

### Correção do João: Rua Antônio Fernandes (Traíras)

A entrada do bairro Traíras, em Mutuípe, é pela **Rua Antônio
Fernandes, hoje asfaltada** (a foto antiga do Street View da
Av. do Cruzeiro mostrava paralelepípedo). **Essa rua não existe com
esse nome no OpenStreetMap** — conferido nos dados baixados (nenhuma
rua "Antônio Fernandes" nem "Cruzeiro" nas cinco cidades). Por isso
**não inventamos o traçado dela**: o que existe é a regra no código
(`CityBuilder.RoadSurface`) de que rua com nome contendo "Avenida",
"Antônio Fernandes" ou "Cruzeiro" recebe asfalto novo — quando o
nome entrar no OSM (ou se um dia desenharmos a rua com GPS/foto do
João), ela já nasce asfaltada. Se a rua aparece no mapa com outro
nome ou sem nome, hoje ela pode estar como paralelepípedo; corrigir
isso de verdade pede o traçado real, não um chute.

## Estrutura do projeto

```
Assets/
  Scripts/            código C# (namespace GemeoDigital)
    Bootstrap.cs      monta tudo sozinho; céu/sol/hora real; nuvens;
                      qualidades; troca de cidade; ReflectionProbe
    CityBuilder.cs    terreno SRTM, ruas, casas, POIs, postes/fiação,
                      vegetação, carros estacionados (a partir do JSON)
    CarFactory.cs     carros procedurais (pintura PBR, freio/setas)
    TrafficSystem.cs  grafo de ruas + tráfego + carro do Street View
    PlayerController.cs  andar/voar seguindo o relevo (PC e toque)
    Hud.cs            interface (botões, joystick, créditos)
    MeshBuilder.cs    meshes combinadas (cor/normal/UV por vértice)
    Materials.cs      materiais PBR + texturas CC0 + procedurais
    GeoAndData.cs     cidades, lat/lon <-> metros, dados OSM, relevo
  Editor/ConfigurarLojas.cs   menu de PlayerSettings p/ as lojas
  Resources/
    Shaders/          VertexColorPBR, FoliageCutout, CloudBillboard
                      (+ VertexColorLit antigo como fallback)
    Textures/         JPGs ambientCG CC0 com .meta
  StreamingAssets/
    Cities/*.json     dados reais do OpenStreetMap por cidade
    Elevation/*.json  grade SRTM por cidade
  Arte/icone-1024.png ícone do app
Packages/manifest.json            só módulos internos do Unity
ProjectSettings/ProjectVersion.txt  Unity 6000.0.23f1
```

Escala: **1 unidade = 1 metro**, origem das coordenadas em Mutuípe,
X = leste, Z = norte. A região inteira tem ~27 × 26 km; só a cidade
atual é construída por vez.

## Limitações honestas da v0.3

- **Não foi testado dentro do editor do Unity** por quem gerou os
  arquivos (o Unity não estava instalado na máquina de geração e
  exige licença). O que foi verificado: todos os scripts (runtime +
  Editor) **compilaram** com o compilador C# `mcs` (Mono) usando
  stubs mínimos só com APIs reais do Unity 6; os JSONs das cidades
  e do relevo foram validados (contagens, grade 25×25, conversão
  norte/sul conferida contra a fórmula da prévia web); o zip foi
  conferido (sem `Library/`, `Temp/` ou `.git`). Mesmo assim, **o
  primeiro Play é o teste de verdade**: se aparecer erro vermelho no
  Console, copie a mensagem inteira e mande para o Muse.
- **Casas são aproximação**: o OSM tem poucas construções desenhadas
  em cidade pequena (Mutuípe: 4). As demais são geradas ao longo das
  ruas reais com estilo genérico — o traçado é real, a casa exata de
  cada lote, não. POIs idem: posição e nome reais, prédio genérico
  pelo tipo.
- **Relevo é grade grossa** (SRTM, ~250 m entre pontos): os morros
  grandes estão certos, mas ladeira curta de rua pode ficar mais
  suave que a real, e a rua pode "flutuar" ou afundar alguns
  centímetros em trecho íngreme.
- Sem pedestres, semáforos ou colisão (dá para atravessar casa/muro);
  carros podem se estranhar raramente num cruzamento apertado.
- À noite os postes/janelas/faróis acendem visualmente, mas não há
  luz pontual de verdade em cada poste (custo no celular).
- O letreiro dos POIs usa a fonte builtin (`LegacyRuntime.ttf`); se
  ela faltar em alguma versão, o jogo mostra só a placa colorida,
  sem quebrar.

## Publicar na Play Store e na App Store

O João confirmou: o destino é as duas lojas. O kit completo (guia,
textos das fichas, política de privacidade, checklist, ícone e
gráfico de destaque) fica na pasta `kit-lojas/` ao lado deste projeto.

No Unity, rode uma vez o menu **Vale Simulador → Configurar para
as lojas** (`Assets/Editor/ConfigurarLojas.cs`): ele ajusta nome do
produto (provisório, sem acento por segurança nos builds — o nome na
loja pode ter acento), bundle id provisório
`com.joaopedro.valesimulator` (provisório; lançamento gratuito por APK/link, sem loja paga),
versão 0.3.0, paisagem, Android IL2CPP + ARM64 + AAB com API alvo 36
(Android 16) e mínima 24, iOS mínimo 13.0 e o ícone de
`Assets/Arte/icone-1024.png`.

Resumo do caminho: Play Console custa US$ 25 uma única vez e conta
pessoal nova exige teste fechado com 12 testadores por 14 dias; App
Store custa US$ 99/ano e o build iOS final exige um Mac com Xcode
(físico, nuvem ou CI). Detalhes e cronograma no `GUIA-PUBLICACAO.md`
do kit. **A conta, o pagamento e o aceite dos contratos são feitos
pelo próprio João, direto nas lojas** — nunca envie documento ou
cartão no chat.

## Próximos passos sugeridos

- Testar o Play e o build no Moto G60; ajustar o Leve com o fps real.
- Desenhar a Rua Antônio Fernandes/Traíras com GPS ou fotos do João
  (e contribuir de volta ao OpenStreetMap).
- Pedestres, semáforos nos cruzamentos principais e colisão simples.
- Clima ao vivo de Mutuípe (chuva, nuvens, temperatura no HUD).
- Avatar do João acenando nas Traíras e modo "seguir o carro do
  Street View".
- Migração URP com editor para validar (passo a passo acima).

## Créditos

- Dados do mapa: **© OpenStreetMap contributors** (ODbL).
- Relevo: **SRTM** (NASA/USGS, domínio público).
- Texturas: **ambientCG** (CC0 1.0) — IDs listados acima.
- Feito com Unity 6. Carros, casas e POIs gerados em código, sem
  assets de terceiros além das texturas CC0 e sem logotipos de marcas.

## Build na nuvem (sem computador) — v0.3.1

O João não tem computador, então o caminho oficial de build é a
**nuvem gratuita do GitHub Actions + GameCI**: um computador emprestado
abre o Unity 6 (6000.0.23f1) e gera o APK (instalar no Moto G60), o
AAB (Play Store) e o WebGL.

- Workflows em `.github/workflows/`: `importar-zip.yml` (sobe o projeto
  a partir de um zip, pensado para celular), `ativacao-licenca.yml`
  (licença Unity Personal gratuita), `build-android.yml` e
  `build-webgl.yml`.
- A cena `Assets/Scenes/Main.unity` é mínima de propósito: o Bootstrap
  cria o mundo em runtime. `Assets/Editor/PreBuildNuvem.cs` aplica
  identidade, paisagem, Android IL2CPP + ARM64, API 24→36 e ícone
  automaticamente antes de cada build.
- Passo a passo completo, feito para celular: **BUILD-NA-NUVEM.md**
  (na raiz deste projeto).
