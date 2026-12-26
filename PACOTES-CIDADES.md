# Pacotes de detalhe por cidade — base + pacotes

Vale Simulador: Os Caminhos até o Vale (V1.0.1), Unity Android/iPhone. Ordem do João 25/12/2026: mínimo 2 GB no Android só de detalhe real que o jogo carrega, sem enchimento; base até 0,5 GB + pacotes por cidade até 1,5 GB cada (Play Asset Delivery / On Demand Resources na loja; aqui os pacotes moram em `Assets/StreamingAssets/Pacotes/<Cidade>/` e o jogo carrega na entrada da cidade via `PacotesCidade.cs`). Pipeline: `hidden_files/preparar_pacotes_cidades.py`.

| Pacote | Itens | Bytes medidos |
|---|---:|---:|
| Mutuipe | 92 | 409422931 |
| Amargosa | 85 | 404812564 |
| Jiquirica | 85 | 398816605 |
| Laje | 85 | 385446235 |
| Ubaira | 82 | 390285986 |
| **Total pacotes** | | **1988784321** |

Conteúdo por pacote (tudo com uso no código, manifesto com fonte/uso/bytes/sha256): texturas CC0 Poly Haven/ambientCG distintas por cidade — slots principais 4096/2048 (reboco, telha, calçada, paralelepípedo, terra, mato, casca, asfalto, rodovia, acostamento, mato regional) e variantes 2048/1024 (plaster2/tiles2/concrete2/cobble2, telhado/parede/calçada variam por casa e rua); céu panorâmico CC0 4096x2048 por cidade; modelos originais OBJ 1:1 (20 árvores de 8 espécies do Vale + arbustos/mobiliário de praça, colocados no mundo); ambientes originais por camada em OGG estéreo streaming; grade longa da emissora própria no dial 96,5 (23 programas de 600 s por cidade, distintos entre cidades, playlist por horário em streaming sob demanda). Nada duplicado entre pacotes; arquivo sem uso no código não entra.

## Rota de download (25/12/2026, depois da Build 13)

A Build 13 compilou de novo o código antigo do GitHub porque o zip
inteiro de 2 GB não sobe pelo GitHub web. Rota nova, base + pacotes:

- **Zip base** (`ValeSimulador-V1.0.1-base-github.zip`): projeto
  Unity completo sem o detalhe pesado, pequeno o bastante para o
  upload web do GitHub e para o workflow "0 - Importar zip do
  projeto" (versão atualizada em `IMPORTAR-ZIP-ATUALIZADO.yml`,
  que sincroniza e apaga o projeto antigo antes de copiar).
- **5 zips de pacote** (`ValeSimulador-V1.0.1-pacote-<Cidade>.zip`,
  manifesto em `MANIFESTO-PACOTES-DOWNLOAD.md`): detalhe da cidade
  + fatia do detalhe compartilhado da base (texturas/áudios que
  moravam em `Resources`), distribuído sem duplicar para a base
  caber no upload. Hospedar fora do repo (release/host), nunca na
  raiz do repositório.
- **Primeira abertura**: `InstaladorPacotes.cs` baixa os 5 pacotes
  (retomável, repetição automática, tela moderna sem botões),
  confere tamanho e SHA-256 do zip e de cada arquivo, instala em
  `persistentDataPath/ValeSimuladorPacotes/V1.0.1/` e só abre o
  mundo com base + pacotes somando pelo menos 2 GB.
- **URL dos pacotes**: único ponto de configuração,
  `UrlBasePacotes` em `Assets/Scripts/InstaladorPacotes.cs`.
  Trocar o endereço de exemplo pelo endereço real depois do upload
  dos 5 zips, mantendo os nomes de arquivo do manifesto, antes de
  compilar a build que vai para o aparelho.
