# Manifesto do subconjunto leve de assets — Unity/Android/iOS

Passada de 25/12/2026 (viagem entre cidades). A biblioteca completa
de assets (50 GB inteiros, edição de PC) **não** entrou no celular:
só este subconjunto medido, otimizado para o Moto G60 (Snapdragon
732G, 8 GB de RAM) e iPhone 8 em diante. Áudios originais do jogo
(emissora própria do dial 96,5 e ambientes, sem nome/voz/áudio de
emissora real) convertidos de WAV para OGG mono com fade nas pontas
para loop sem clique; texturas CC0 do Poly Haven reduzidas
(diffuse 1024 px, normal/roughness 512 px, .meta com teto igual ao
tamanho real e Android/iOS comprimindo no build).

| Arquivo no projeto | Fonte na biblioteca | Uso | Bytes medidos |
|---|---|---|---:|
| `Assets/Resources/AudioVale/radio965_manha.ogg` | audio/radio_965_manha_forro_1.wav (300 s) | programa da manhã da emissora 96,5, trecho de 180 s, mono OGG q2 | 1998349 |
| `Assets/Resources/AudioVale/radio965_tarde.ogg` | audio/radio_965_tarde_sertanejo_1.wav (300 s) | programa da tarde, 180 s, mono OGG q2 | 1092229 |
| `Assets/Resources/AudioVale/radio965_noite.ogg` | audio/radio_965_noite_seresta_1.wav (300 s) | programa da noite, 180 s, mono OGG q2 | 1084119 |
| `Assets/Resources/AudioVale/radio965_estrada.ogg` | audio/radio_965_estrada_do_vale_1.wav (600 s) | programa de estrada dirigindo, 180 s, mono OGG q2 | 1805157 |
| `Assets/Resources/AudioVale/radio965_vinheta.ogg` | audio/radio_965_vinheta_1.wav (8 s) | vinheta da emissora, inteira, mono OGG q3 | 32752 |
| `Assets/Resources/AudioVale/amb_cidade.ogg` | audio/cidade_mutuipe_centro_loop.wav | ambiente do centro, loop de 45 s, mono OGG q1 | 337418 |
| `Assets/Resources/AudioVale/amb_bairro.ogg` | audio/cidade_mutuipe_trairas_loop.wav | ambiente de bairro, loop de 45 s, mono OGG q1 | 336454 |
| `Assets/Resources/AudioVale/amb_feira.ogg` | audio/feira_livre_loop.wav | feira livre, loop de 45 s, mono OGG q1 | 331654 |
| `Assets/Resources/AudioVale/amb_passaros.ogg` | audio/passaros_manha_loop.wav | passarinhos de manhã, loop de 45 s, mono OGG q1 | 311644 |
| `Assets/Resources/AudioVale/amb_grilos.ogg` | audio/noite_grilos_loop.wav | grilos da noite, loop de 45 s, mono OGG q1 | 444964 |
| `Assets/Resources/AudioVale/amb_chuva.ogg` | audio/chuva_leve_loop.wav | chuva leve, loop de 45 s, mono OGG q1 | 334178 |
| `Assets/Resources/AudioVale/amb_onibus_rodovia.ogg` | audio/onibus_interior_rodovia_loop.wav | interior do ônibus na rodovia, loop de 45 s, mono OGG q1 | 335973 |
| `Assets/Resources/Textures/rodovia_asfalto.jpg` | texturas/polyhaven/asphalt_07 (diff 8K, CC0) | pista das rodovias, 1024 px | 238941 |
| `Assets/Resources/Textures/rodovia_asfaltoN.jpg` | texturas/polyhaven/asphalt_07 (nor_dx 8K, CC0) | normal da pista, 512 px, verde invertido p/ OpenGL | 48159 |
| `Assets/Resources/Textures/acostamento.jpg` | texturas/polyhaven/gravel_road (diff 8K, CC0) | acostamento/vicinal, 1024 px | 27399 |
| `Assets/Resources/Textures/acostamentoN.jpg` | texturas/polyhaven/gravel_road (nor_dx 8K, CC0) | normal do acostamento, 512 px | 69081 |
| `Assets/Resources/Textures/acostamentoR.jpg` | texturas/polyhaven/gravel_road (rough 8K, CC0) | roughness do acostamento, 512 px | 26252 |
| `Assets/Resources/Textures/mato_regional.jpg` | texturas/polyhaven/sparse_grass (diff 8K, CC0) | terreno regional, 1024 px | 242409 |
| `Assets/Resources/Textures/mato_regionalN.jpg` | texturas/polyhaven/sparse_grass (nor_dx 8K, CC0) | normal do terreno regional, 512 px | 92150 |
| `Assets/Resources/Textures/mato_regionalR.jpg` | texturas/polyhaven/sparse_grass (rough 8K, CC0) | roughness do terreno regional, 512 px | 26203 |

**Total do subconjunto: 9215485 bytes (0.009215 GB).**
Rádio longo entra em streaming no import (loadType Streaming);
ambientes em Compressed In Memory. Nada da biblioteca foi copiado
inteiro e nenhum arquivo truncado foi contado (o normal map
asphalt_07 da biblioteca estava truncado em 54 bytes no fim e foi
decodificado com tolerância antes de reduzir).

## Orçamento Android/iPhone rumo a 1 GB — 25/12/2026

Teto de **1 GB sem encher**: peso só entra se melhorar o que o João
vê/ouve no Moto G60. A biblioteca de 50 GB inteiros continua sendo
da edição de PC; céu HDRI dela **não** entrou no celular porque o
código usa o shader próprio `SkyGradient` (gradiente/sol/estrelas
por hora da Bahia) — HDRI seria peso morto. Modelos glTF também
não: o mundo mobile é procedural por código e nenhum modelo novo
seria carregado sem mudar `Assets/Scripts`.

Integração sem tocar nos scripts: os arquivos abaixo substituem,
**com os mesmos nomes**, os que `Materials.cs`, `AudioVale.cs` e
`PhoneHud.cs` já carregam de `Resources`. Pipeline reproduzível:
`hidden_files/preparar_subset_android_1gb.py` (fora do projeto).
Trava de importação e auditoria de tamanho:
`Assets/Editor/OrcamentoMobile.cs` (menu "Vale Simulador/Auditar
orçamento mobile (1 GB)" e aviso no pré-build, sem falhar o build).

### Tetos por categoria (bytes de fonte no projeto)

| Categoria | Teto | Medido 25/12/2026 |
|---|---:|---:|
| Resources/Textures | 80.000.000 | 19.647.509 |
| Resources/AudioVale | 300.000.000 | 28.956.740 |
| StreamingAssets (OSM/relevo/estradas, crédito OSM mantido) | 60.000.000 | 3.030.235 |
| Arte/ícone | 5.000.000 | 1.895.334 |
| Scripts+Editor+shaders+cenas | 10.000.000 | ~1.120.000 |
| **Fonte no projeto** | **455.000.000** | **~54.700.000 (0,055 GB)** |
| Reserva estimada engine/IL2CPP/nativo (estimativa, não medição) | 150.000.000 | — |
| **Teto total estimado** | **605.000.000 (0,605 GB)** | abaixo de 1 GB |

Antes desta passada o projeto media 29.025.748 bytes (0,029 GB):
texturas 14.506.660, áudio 8.449.739, dados 3.030.235, ícone
1.895.334, scripts 1.042.841, resto 100.939. O crescimento é
detalhe real (resolução e duração), não enchimento; o tamanho
final do AAB/IPA só a build na nuvem confirma (textura comprime
ETC2/ASTC no build, áudio já vai em Vorbis).

### O que melhorou nesta passada

Texturas CC0 Poly Haven (mesmas fontes da tabela acima, resolução
mobile maior: diffuse 2048, normal/roughness 1024; normal com
verde invertido DirectX→OpenGL; `.meta` com teto igual ao real):

| Arquivo | Fonte CC0 | Antes | Depois |
|---|---|---:|---:|
| rodovia_asfalto.jpg | asphalt_07 diff | 238.941 | 1.405.643 |
| rodovia_asfaltoN.jpg | asphalt_07 nor_dx | 48.159 | 933.217 |
| acostamento.jpg | gravel_road diff | 27.399 | 123.648 |
| acostamentoN.jpg | gravel_road nor_dx | 69.081 | 663.187 |
| acostamentoR.jpg | gravel_road rough | 26.252 | 108.688 |
| mato_regional.jpg | sparse_grass diff | 242.409 | 1.241.024 |
| mato_regionalN.jpg | sparse_grass nor_dx | 92.150 | 1.292.057 |
| mato_regionalR.jpg | sparse_grass rough | 26.203 | 143.964 |

As demais texturas (ambientCG CC0: asphalt, cobble, dirt,
concrete, grass, plaster, tiles, bark) já estavam em diffuse
2048/normal 1024 e não foram duplicadas nem trocadas sem teste
visual no aparelho.

Áudio original do jogo (emissora própria dial 96,5, sem nome/voz/
transmissão de emissora real), OGG Vorbis mono 44,1 kHz:

| Arquivo | Fonte original | Duração | Depois |
|---|---|---:|---:|
| radio965_manha.ogg | manha_forro_1 + _2 (crossfade 2 s) | 598 s | 6.531.153 |
| radio965_tarde.ogg | tarde_sertanejo_1 + tarde_forro_1 | 598 s | 4.906.088 |
| radio965_noite.ogg | noite_seresta_1 + madrugada_seresta_1 | 598 s | 3.431.632 |
| radio965_estrada.ogg | estrada_do_vale_1 inteiro | 600 s | 5.989.634 |
| amb_*.ogg (7 ambientes) | loops originais da biblioteca | 150 s cada | 1.023.746–1.489.762 cada |

Rádio: q2, `loadType Streaming`, `preloadAudioData 0`,
`loadInBackground 1` — duração maior sem crescer a RAM. Ambientes:
q1, Compressed In Memory, fade de 1,5 s nas pontas p/ loop.
Vinheta (8 s) inalterada. Antes: rádio 180 s/faixa e ambientes
45 s; a repetição percebida cai ~3,3x.

### Verificação e limites

- JPEGs decodificados e conferidos (2048/1024), OGGs decodificados
  inteiros com ffmpeg (598–600 s rádio, 150 s ambientes, mono),
  nenhum duplicado por hash em Resources, `.meta`/guid preservados.
- Compilação C# com stubs fora do editor: scripts + Editor
  (incl. OrcamentoMobile.cs), zero erros. **Não compilado no
  Unity nem testado no Moto G60/iPhone**: primeira build na nuvem
  é o teste real (importação ETC2/ASTC, streaming do rádio,
  memória com texturas 2048 na qualidade máxima padrão).
- Sem marca sem licença: texturas CC0 com fonte acima, áudio
  original, dados OSM com crédito; nenhum nome/logo de terceiro
  entrou nesta passada.

## Base + pacotes por cidade rumo a 2 GB — 25/12/2026 (tarde)

Ordem nova do João substitui o teto de 1 GB acima: **mínimo 2 GB no
Android só de detalhe real que o jogo carrega, sem enchimento**, com
base até 0,5 GB + pacotes por cidade até 1,5 GB cada (total até
4 GB). Estrutura e primeira leva em `PACOTES-CIDADES.md` e
`Assets/StreamingAssets/Pacotes/<Cidade>/` (manifesto com fonte, uso,
bytes e sha256 por item), carregados na entrada da cidade por
`PacotesCidade.cs`.

**Leva 2 GB fechada na fonte (25/12/2026, noite):** pacotes somam
1.988.784.321 bytes (Mutuípe 409.422.931, Amargosa 404.812.564,
Jiquiriçá 398.816.605, Laje 385.446.235, Ubaíra 390.285.986 — cada
um bem abaixo do teto de 1,5 GB); base fonte 58.671.116 bytes
(abaixo do teto de 0,5 GB, mesmo somando a reserva estimada de
engine do `OrcamentoMobile`); base + pacotes na fonte =
2.047.455.437 bytes (**2 GB inteiros**); projeto integrado
2.047.660.369 bytes em disco; biblioteca 50 GB inteiros; build
compilada 0 GB inteiros (não compilado no Unity nem testado no
Moto G60 — tamanho instalado real só a build na nuvem/aparelho
confirma: a build comprime a base e soma a engine, os pacotes em
StreamingAssets viajam como estão). Conteúdo carregável por
pacote: texturas CC0 distintas por cidade (slots principais
4096/2048 + rodovia/acostamento/mato regional + variantes
plaster2/tiles2/concrete2/cobble2 com baldes próprios no
CityBuilder), céu panorâmico CC0 4096x2048 (Ubaíra segue com o
céu gradiente: o EXR com alpha da biblioteca não decodifica
aqui), 20 árvores OBJ originais de 8 espécies + mobiliário de
praça colocados no mundo, ambientes originais por camada em
streaming e grade longa da emissora própria 96,5 (23 programas
de 600 s por cidade, distintos entre cidades, playlist por
horário em streaming sob demanda). A maior fatia do peso é a
grade de rádio; nada duplicado entre pacotes (auditoria
`audit_pacotes_cidades.py` exit 0, manifesto == disco por
sha256). A divisão física base/pacotes na loja (Play Asset
Delivery / On Demand Resources) ainda precisa ser configurada
no editor/loja: hoje os pacotes viajam dentro do
StreamingAssets do projeto.
