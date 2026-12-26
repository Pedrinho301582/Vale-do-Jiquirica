# Vale Simulador: Os Caminhos até o Vale — Unity 6 (V1.0.1)

> Atualização de 25/12/2026 (pedestres e vida nas margens):
> pontos de ônibus intermunicipal com abrigo/banco/placa genérica
> nas rodovias de ligação (um de cada lado a cada ~2,6 km fora
> das cidades), gente esperando em pé/sentada com mala e sacola,
> gente andando no acostamento de frente para o tráfego, casas
> de beira de estrada com varanda/cerca/caminho/varal/árvore/
> cachorro/galinha/moto genérica e mais vida casa por casa perto
> do centro (cadeira, bicicleta, rede, cachorro, vasos). Pool
> limitado por qualidade e cull por distância para o Moto G60;
> posição exata dos pontos/casas rurais é preenchimento
> provisório do estilo rural, não dado mapeado. Tráfego, rádio
> 96,5, frota 001-031, F1-F9 e só primeira pessoa mantidos.
>
> Atualização de 25/12/2026: **viagem entre cidades de verdade**.
> As rodovias de ligação reais (BR-420, BA-026, BA-120, BA-046,
> BA-540, traçado do OpenStreetMap) ligam Mutuípe, Amargosa,
> Jiquiriçá, Laje e Ubaíra com relevo real, placas de destino e
> de chegada, escudos da via, vegetação nas margens, balizadores
> e tráfego intermunicipal. Cada cidade entra na altitude real
> dela (Amargosa +152 m, Ubaíra +123 m, Jiquiriçá +102 m, Laje
> −50 m em relação a Mutuípe). As cidades detalhadas carregam ao
> aproximar e descarregam longe (streaming), mantendo posição e
> continuidade do jogador/ônibus. **Não há atalho de viagem**: o
> F9 antigo de trocar de cidade e o botão "Ir" do app Cidades
> saíram; F9 agora liga/desliga a emissora própria do jogo no
> dial **96,5**, e o app Cidades mostra as distâncias de estrada
> auditadas (Mutuípe→Jiquiriçá 11,0 km, →Laje 13,0 km, →Ubaíra
> 22,4 km, →Amargosa 29,9 km). Som ambiente do Vale (centro,
> bairro, feira, passarinhos, grilos, chuva, interior do ônibus
> na rodovia) e texturas de rodovia/acostamento/mato entraram de
> um subconjunto leve da biblioteca de assets, medido no
> MANIFESTO-ASSETS-MOBILE.md. Nome oficial trocado pelo João em
> 25/12/2026 para **Vale Simulador: Os Caminhos até o Vale**.
> Lançamentos: Steam/PC (Unreal) 7/1/2027, Play Store/Android
> (Unity) 19/1/2027, Apple Store/iPhone (Unity) 3/2/2027.

> Atualização de 24/12/2026: UI moderna e remoção completa do
> veículo com câmera no teto que circulava nas versões antigas,
> junto com seus alertas no HUD/celular. O **Acenar** continua
> como aceno genérico para a rua, agora só pela tecla **F4**.
> Nome oficial, V1.0.1, 5 cidades, escolas, ônibus escolar,
> celular no jogo e qualidade Alta padrão seguem como estavam.
>
> Também em 24/12/2026, por ordem do João: **sem nome das cidades
> na parte superior, sem voar e sem nenhum botão na tela** —
> tela limpa, como na vida real. Saíram botões laterais, joystick
> de toque, volante/pedais de toque e botões de porta/buzina/sair.
> Tudo é por teclado/mouse, nas teclas **F1–F9** do João (lista
> em Controles). O celular **dentro** do jogo (F2) continua com
> ícones clicáveis: é o
> aparelho do personagem, não botão flutuante. Limitação honesta:
> no Android, sem teclado/controle externo, não há como andar
> nem dirigir — não há botão escondido.
>
> Também em 24/12/2026: quatro silhuetas de micro-ônibus brasileiro
> definidas pelo João, modeladas pelo formato/proporções/clima com
> nomes genéricos e emblema próprio do jogo (nenhum nome/logo de
> marca no jogo publicado): escolar grande amarelo da prefeitura
> (9,50 m, frente alta, faixa escolar, porta dianteira), urbano
> arredondado de faróis grandes (8,80 m), urbano compacto mais
> baixo de vidros amplos (7,60 m) e urbano de frente inclinada e
> grade larga (9,20 m, o que o João dirige). Na qualidade Alta os
> três urbanos circulam juntos e param nos pontos; o escolar passa
> pelas escolas e para com porta aberta e luzes âmbar.
>
> Também em 24/12/2026, por ordem do João: **só primeira pessoa
> nas câmeras**. A pé, olhos do jogador; dirigindo,
> somente a cabine nos olhos do motorista (arrastar olha ao redor
> sem sair do banco). Não existe vista de fora do ônibus nem
> alternância de câmera.

## O que mudou na v0.6 — régua Rodobus Simulador (19/12/2026)

O João definiu: igual ou melhor que o Rodobus Simulador. Entrou o
**modo dirigir o ônibus urbano** velocímetro, câmera no banco do motorista, porta
que abre parado, buzina; PC: WASD, P/H/G), **ônibus urbano
detalhado** com letreiro de destino/linha, porta dupla, catraca,
corrimãos e passageiros circulando e parando nos pontos em todas as
qualidades, **semáforos funcionais** nos cruzamentos principais
(o tráfego freia no vermelho), **pedestres** andando nas calçadas
das ruas reais e o **Acenar** na tecla F (braço acenando para
a rua). Sem colisão
ainda — documentado no REALISMO.md.

**Vale Simulador** é um gêmeo digital "como na vida real" das cidades de **Mutuípe, Amargosa,
Jiquiriçá, Laje e Ubaíra** (Vale do Jiquiriçá, BA), feito para o João,
que mora nas Traíras, em Mutuípe. Ande pelas ruas de verdade da
cidade, dirija o ônibus e acene para quem estiver passando. 👋

Roda no **computador** (teclado/mouse) e no Android com teclado/
controle externo — sem botões na tela, por ordem do João.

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
e vidro escuro. Logo realista nova (pedido do
João) aplicada ao build. Honestidade: ainda é geometria
procedural — longe de fotogrametria/"vida real"; falta conferir
no aparelho (FPS, cores) e as posições das escolas seguem
provisórias até o João confirmar.

## O que mudou na v0.4 — "a vida real dentro do jogo" (19/12/2026)

Pedido do João: carros reais, ônibus escolares da prefeitura e
aplicativos dentro do celular do jogo. Lançamento gratuito marcado
para **25/12/2026 (Natal)** — APK/link compartilhável, sem loja paga.
Direção de arte (esclarecimento dele): referências de rua servem
só como guia do **estilo geral** das ruas de Mutuípe; tudo é **modelado manualmente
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
- **Celular dentro do jogo** (`PhoneHud.cs`, tecla
  C): apps próprios, sem marcas reais — **Mapa** (ruas reais da
  cidade, posição/direção, escolas, norte, zoom), **Câmera** (foto
  de verdade salva na pasta do jogo), **Mensagens** (avisos do carro
  do ônibus escolar), **Relógio/Clima** (hora real da Bahia),
  **Rádio** (estações fictícias locais com música gerada em código),
  **Cidades** (agenda das 5, tocar viaja) e **Ajustes** (qualidade
  Leve/Normal/Alta).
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

- **Topografia primeiro (25/12/2026)**: cada cidade tem grade fina de
  elevação real Terrarium/AWS Open Data z13 (SRTM/GMTED compilado,
  321×321, passo de 25 m, raio de 4 km, em
  `Assets/StreamingAssets/Elevation/`) e o relevo regional entre as
  cidades tem grade de ~100 m no mesmo datum — emenda cidade×rodovia
  sem degrau, bancada de rua com rampa máxima de 15%, casas com
  fundação assentada e jogador/ônibus com o pé no chão
  (`hidden_files/audit_topografia.py`). O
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
- **Três qualidades — Leve / Normal / Alta** (tecla Q, escolha
  salva): resolução, sombras, distância de visão/névoa e quantidades
  de carros, casas, árvores e capim. **Leve é o padrão no Android**
  (pensado para o Moto G60 do João).

Continua valendo da v0.1: as cinco cidades a partir de dados reais do
OpenStreetMap (traçado real das ruas, rio Jiquiriçá, construções
extrudadas), tráfego pela mão direita sobre a rede de ruas reais com
tráfego circulando pelas ruas, andar em primeira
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

**Sem nenhum botão na tela** (ordem do João em 24/12/2026): só
teclado/mouse. Cartão de informações e velocímetro são
instrumentos, não botões. O celular dentro do jogo (tecla C)
continua com ícones clicáveis, pois é o aparelho do personagem:
realista no formato/clima dos celulares da rua (moldura fina,
câmera de furo, conjunto de câmeras traseiras, brilho de vidro,
barra de status e papel de parede do vale), com marca própria
genérica **VALE** e apps próprios — sem nome/logo de marca de
terceiro nem sistema idêntico.

| Tecla | Ação |
|---|---|
| W A S D / setas | andar / dirigir (seguindo o relevo) |
| Mouse (clique captura, Esc solta) | olhar; dirigindo, arrastar olha ao redor da cabine |
| Shift | correr |
| F1 | ajuda / lista de controles (abre e fecha) |
| F2 | celular do jogo (abre e fecha) |
| F3 | entrar/sair do ônibus para dirigir |
| F4 | acenar |
| F5 | porta do ônibus (dirigindo) |
| F6 | buzina |
| F7 | farol |
| F8 | limpador de para-brisa |
| F9 | rádio do Vale no dial 96,5 (liga/desliga) |

**Android:** sem botões/joystick de toque, é preciso teclado ou
controle externo para andar e dirigir. Limitação assumida por
ordem do João — nenhum botão escondido foi mantido.

