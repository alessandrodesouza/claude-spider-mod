# claude-spider-mod

[![CI](https://github.com/alessandrodesouza/claude-spider-mod/actions/workflows/ci.yml/badge.svg)](https://github.com/alessandrodesouza/claude-spider-mod/actions/workflows/ci.yml)
[![Licença: Unlicense](https://img.shields.io/badge/licen%C3%A7a-Unlicense-blue.svg)](LICENSE)
![Plataforma: Windows + WSL 2](https://img.shields.io/badge/plataforma-Windows%20%2B%20WSL%202-0078D6.svg)
![Claude Code](https://img.shields.io/badge/Claude%20Code-mod-D97757.svg)
![TypeScript](https://img.shields.io/badge/TypeScript-hooks-3178C6.svg)
![PowerShell + WPF](https://img.shields.io/badge/PowerShell%20%2B%20WPF-overlay-5391FE.svg)

Um mod para o [Claude Code](https://claude.com/claude-code) que coloca um personagem andando pela tela e que mostra, pela cor e pelo lugar onde ele está, o que as suas sessões do Claude estão fazendo: processando, esperando você, prontas ou com falha. São seis personagens, em três famílias: aranhas (a aranha-chip, a aranha 3D e a tarântula 3D), o mascote do Claude (em pixel art e em 3D) e o R2-D2.

Com várias sessões abertas em painéis (tmux, herdr), a figura vai até a sessão que acabou de começar a trabalhar ou que está esperando uma resposta sua. Assim dá para acompanhar tudo sem ficar trocando de aba.

![Os seis personagens: aranha-chip, aranha 3D, tarântula 3D, mascote, mascote 3D e R2-D2](docs/personagens.png)

> Projeto pessoal e sem fins lucrativos, feito por fã. Não tem nenhuma ligação com a Lucasfilm ou a Disney; Star Wars, R2-D2 e os demais nomes e personagens são marcas dos seus donos.

## Sumário

- [Funcionalidades](#funcionalidades)
- [Personagens](#personagens)
- [Ambientes suportados](#ambientes-suportados)
- [Requisitos](#requisitos)
- [Instalação](#instalação)
- [Uso](#uso)
- [Como funciona](#como-funciona)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Configuração](#configuração)
- [Desenvolvimento](#desenvolvimento)
- [Problemas conhecidos](#problemas-conhecidos)
- [Contribuindo](#contribuindo)
- [Licença](#licença)

## Funcionalidades

- **Estado das sessões pela cor**:

  | Cor | Estado |
  |---|---|
  | Verde | Pronta ou dormindo |
  | Terracota | Processando |
  | Violeta | Só trabalho em segundo plano (agentes, comandos, monitores) |
  | Âmbar | Esperando você (uma pergunta, um plano para aprovar, uma resposta) |
  | Vermelho (pisca) | Falha |

- **Vai até a sessão certa**: quando uma sessão começa a processar, a figura corre até o painel dela, para logo acima da caixa de digitação e passeia por ali um tempo. Quando uma sessão espera você, ela vai até lá e avisa com um toque baixo. Se a sessão está numa aba escondida, ela vai até o nome da aba.
- **Nunca cobre o que você digita**: ela não para nem passeia sobre as últimas linhas de cada painel, onde fica a caixa de digitação.
- **Some com o mouse**: passe o mouse por cima e todas as figuras somem até o mouse andar de novo. A janela não pega cliques nem foco.
- **Modo "uma por sessão"** (`/spider multi`): além da figura de sempre, aparece uma figura extra para cada outra sessão rodando, presa só àquela sessão; ela some quando a sessão termina. Contando as figuras, você sabe quantas sessões estão trabalhando.
- **Uso da conta**: de vez em quando a figura mostra quanto da janela de 5 horas e da semana você já usou, com um bip baixo quando o uso está alto.
- **Personagens à escolha**: seis, cada um com o seu jeito de andar e os seus efeitos (veja [Personagens](#personagens)). Em todos, o brilho em volta e os olhos ou luzes levam a cor do estado.

## Personagens

Troque de personagem com `/spider <nome>`. A escolha vale para todas as sessões.

### Aranhas

Ao ver uma sessão começar a processar, as aranhas lançam um fio de seda até o painel dela. O fio bate e se abre num respingo de teia, e elas vão atrás soltando o fio de segurança. De tempos em tempos (a cada 8 a 20 minutos), tecem uma **teia na tela inteira**: ela sai da aranha em pouco mais de um segundo, fica 2 segundos e é recolhida de volta para dentro dela.

| Personagem | Comando | Como é |
|---|---|---|
| Aranha-chip | `/spider aranha` | Desenho 2D: um chip DIP cujos pinos viram oito patas articuladas, com LEDs no lugar dos olhos. É a forma padrão e a mais leve. |
| Aranha 3D | `/spider aranha3d` | Uma viúva-negra em 3D, desenhada pela placa de vídeo. Vira o corpo antes de mudar de direção, e às vezes vai embora pelo fundo da tela e volta andando, ou chega bem perto. |
| Tarântula 3D | `/spider aranha3d-2` | Uma caranguejeira peluda de joelhos vermelhos, com os mesmos passeios da aranha 3D. |

No modo `multi`, com uma aranha 3D escolhida, de vez em quando uma figura extra aparece como a outra aranha 3D.

### Mascote do Claude

O bichinho do logo do Claude Code: um bloco com dois olhos, bracinhos e quatro perninhas. Ao ver uma sessão começar, ele dispara uma **rajada de bits** que corre por um fio de bits até o painel e se espalha. Quando mostra o uso da conta, ele ergue o painel com os bracinhos, como quem levanta um peso.

| Personagem | Comando | Como é |
|---|---|---|
| Mascote | `/spider mascote` | Pixel art 2D, um pouco transparente. De lado mostra o narizinho; de costas, o bumbum de desenho animado. |
| Mascote 3D | `/spider mascote3d` | O mesmo bichinho em volume. De vez em quando tropeça e cai de cara, e se levanta. |

### R2-D2

`/spider r2d2`. O droide em 3D, com texturas de metal gastas. Ele rola balançando no modo de três pernas e volta a duas quando para. Também gira a cúpula olhando em volta e pisca as luzes da cúpula. O olho de radar leva a cor do estado.

- **Sabre de luz**: no lugar do fio de seda, acende um sabre de luz semitransparente (dá para ler através dele) até o painel da sessão, com faíscas no ponto onde bate.
- **Voz**: de vez em quando fala em bipes sintetizados, bem baixinhos para não atrapalhar. Fica mudo das 20h às 9h, quando está dormindo há tempo e quando a janela está escondida.
- **Cenas de Star Wars**: no lugar da teia na tela inteira, passa uma de **24 cenas**, quase transparente, sorteada a cada vez, com posição, direção e distância também sorteadas:

  | | | |
  |---|---|---|
  | Destróier Estelar (em vários trajetos) | Tropa de stormtroopers marchando | X-wing perseguido por dois caças TIE |
  | Estrela da Morte surgindo no canto | AT-ATs caminhando ao longe | Salto para o hiperespaço |
  | Millennium Falcon | Esquadrilha de caças TIE | Esquadrilha de X-wings |
  | Duelo de sabres de luz | Capacete do Darth Vader | BB-8 rolando |
  | Droide sonda | Campo de asteroides | Corrida na vala da Estrela da Morte |
  | Letreiro de abertura (com textos de paródia) | Os dois sóis de Tatooine | Motos speeder |
  | A-wing | Ônibus imperial decolando | Holograma azul |
  | Explosão com o anel | Sandcrawler com jawas | Rajadas de tiros de blaster |

  ![Algumas das cenas de Star Wars](docs/cenas.png)

  <sub>Algumas das cenas, renderizadas sem a transparência. Na tela elas passam quase invisíveis, por cima do que você está lendo.</sub>

## Ambientes suportados

A figura "solta no monitor" (o modo padrão, `tela`) é uma janela WPF do Windows, aberta pelo PowerShell a partir do WSL. Por isso **esse modo precisa do Windows com WSL 2**. O modo `terminal` desenha a figura dentro do próprio Claude Code, numa faixa acima do prompt, e não depende do Windows.

| Ambiente | Modo `tela` (monitor) | Modo `terminal` | Observações |
|---|---|---|---|
| WSL 2 + Windows Terminal, sem multiplexador | ✅ Funciona | ✅ Funciona | A figura fica na janela do terminal inteira. |
| **tmux** no WSL (Windows Terminal) | ✅ Funciona | ✅ Funciona | Vai até o painel de cada sessão. Também lida com tmux aninhado (uma sessão tmux dentro de um painel de outra). |
| **herdr TUI** (`herdr`, multiplexador no terminal) | ✅ Funciona | ✅ Funciona | Testado com o herdr 0.9.5. Sessões em outra aba: vai até o nome da aba. Em outro workspace: vai até o nome do workspace na barra lateral. |
| **herdr app** (janela WSLg "Herdr") | ✅ Funciona | ✅ Funciona | Lê o layout do app e a árvore de painéis para achar cada sessão na tela. Se a aba está escondida, vai até o rótulo dela. |
| **Terminal integrado do VS Code** (VS Code no Windows, com WSL remoto) | ✅ Funciona | ✅ Funciona | Testado com o VS Code 1.146. A figura anda dentro do painel do terminal, que o overlay acha pela acessibilidade do Windows (UI Automation). Com várias janelas do VS Code, escolhe a que tem a pasta da sessão no título. Com o terminal dividido, usa o maior. Se o painel está fechado, a figura fica livre na tela. Um tmux dentro do terminal do VS Code ainda não é suportado no modo `tela`: o overlay procura o tmux numa janela do Windows Terminal. |
| Linux nativo ou macOS | ❌ Não funciona | ⚠️ Não testado | O modo `tela` depende do `powershell.exe` do Windows. O modo `terminal` deve funcionar, mas não foi testado fora do WSL. |
| Windows sem WSL (Claude Code nativo) | ❌ Não suportado | ⚠️ Não testado | O mod lê o estado pelo caminho `\\wsl.localhost` e chama o PowerShell pelo `/mnt/c`. |

A ordem de detecção, em cada sessão, é: tmux → herdr TUI → herdr app → VS Code (`TERM_PROGRAM=vscode`) → WSL puro.

Detalhes:

- **Vários monitores**: a janela da figura cobre a área virtual de todos os monitores.
- **Escala de tela (DPI)**: as posições são calculadas em DIPs do WPF, que acompanham a escala do Windows.
- **As formas 3D** são desenhadas pela placa de vídeo (WPF `Viewport3D`). Numa máquina sem aceleração, elas ficam lentas.

## Requisitos

- Windows 10 ou 11 com **WSL 2**. A distribuição precisa aparecer em `\\wsl.localhost\<distro>`.
- **Windows PowerShell 5.1** em `C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe`, que já vem no Windows, e o **.NET Framework 4.x** (WPF).
- **Claude Code** com suporte a mods (plugins com `hooks` em TypeScript).
- Opcional: `tmux`, `herdr` ou o app herdr, para o mapeamento por painel.

## Instalação

1. Clone o repositório na pasta de skills do Claude Code, com o nome `spider`:

   ```bash
   git clone https://github.com/alessandrodesouza/claude-spider-mod.git ~/.claude/skills/spider
   ```

2. Abra (ou reinicie) uma sessão do Claude Code. O mod registra o comando `/spider` e, ligado, abre a janela da figura no Windows.

3. Na primeira vez, o Windows pode levar alguns segundos para compilar as partes em C# (as formas 3D e as cenas).

## Uso

Tudo pelo comando `/spider`, em qualquer sessão. A escolha vale para todas as sessões.

| Comando | O que faz |
|---|---|
| `/spider` | Liga ou desliga |
| `/spider on` · `/spider off` | Liga · desliga |
| `/spider tela` | Figura solta no monitor (padrão) |
| `/spider terminal` | Figura numa faixa acima do prompt de cada sessão |
| `/spider multi` | Liga ou desliga uma figura por sessão rodando |
| `/spider aranha` · `aranha3d` · `aranha3d-2` | Aranha-chip · aranha 3D · tarântula 3D |
| `/spider mascote` · `mascote3d` | Mascote em pixel art · mascote 3D |
| `/spider r2d2` | R2-D2 com as cenas de Star Wars |

## Como funciona

```
 Sessão do Claude Code (WSL)                          Windows
 ┌──────────────────────────────┐   ~/.claude/spider   ┌──────────────────────────────┐
 │ hooks/register.tsx           │   ├ switch.json  ──► │ overlay/spider-overlay.ps1   │
 │  · escuta os eventos (turno, │   ├ sessions/*.json ►│  · janela WPF transparente,  │
 │    ferramentas, agentes)     │   └ overlay.json ◄── │    por cima, sem clique      │
 │  · descobre o painel (tmux,  │                      │  · anda, anima e desenha     │
 │    herdr) e grava o estado   │ ── powershell.exe ─► │    as formas e efeitos       │
 └──────────────────────────────┘   (abre se parado)   └──────────────────────────────┘
```

1. **Em cada sessão**, `hooks/register.tsx` escuta os eventos do Claude Code: início e fim de turno, ferramentas que pedem a sua resposta, agentes e tarefas em segundo plano, falhas.
   - Com eles, `hooks/brain.ts` decide o estado da sessão.
   - A sessão descobre onde está na tela: no tmux, com `tmux display-message`; no herdr TUI, com `herdr api snapshot`; no herdr app, pelo layout e pela árvore de abas; no VS Code, ela só avisa as colunas e a pasta, e o overlay acha o painel do terminal na janela do VS Code.
   - O estado e a posição vão para um relatório em `~/.claude/spider/sessions/<sessão>.json`, renovado a cada segundo.
2. **A escolha do `/spider`** vai para `~/.claude/spider/switch.json`, que todas as sessões leem.
3. **No Windows**, `overlay/spider-overlay.ps1` lê esses arquivos pelo caminho `\\wsl.localhost\<distro>\...` e move a figura. Ele grava a própria pulsação e a posição da janela do herdr em `overlay.json`. Se a pulsação para, uma das sessões abre o overlay de novo.
   - Só roda uma janela principal por vez; uma segunda instância sai na hora.
   - No modo `multi`, cada figura extra é outra instância (`-Follow <sessão>`) que segue só aquela sessão.
4. **As formas 3D e as cenas** são classes C# (`overlay/*.cs`) compiladas na hora com `Add-Type` e desenhadas com WPF 3D. As texturas e os sons (os bipes do R2-D2) são gerados em memória, sem arquivos de mídia.

No modo `terminal`, nada disso roda no Windows. `hooks/sprite.ts` desenha a figura em texto, numa faixa acima do prompt de cada sessão, e `brain.ts` decide para qual sessão ela anda.

## Estrutura do projeto

```
.claude-plugin/plugin.json   manifesto do mod
hooks/
  hooks.json                 módulos que o Claude Code carrega
  register.tsx               eventos, comando /spider, relatórios e abertura do overlay
  brain.ts                   estado (humor) da sessão, legendas e decisões do modo terminal
  sprite.ts                  desenho da figura em texto (modo terminal)
  herdr.ts                   posição das sessões no herdr app
  herdr-tui.ts               posição das sessões no herdr TUI
overlay/
  spider-overlay.ps1         a janela no Windows: movimento, formas 2D, teia, uso, sons
  spider3d.cs                aranha 3D
  tarantula3d.cs             tarântula 3D
  mascot3d.cs                mascote 3D
  r2d2.cs                    R2-D2, sabre de luz e voz
  orbweb.cs                  teia na tela inteira
  vscode.cs                  onde fica o terminal integrado do VS Code
  starship.cs                Destróier Estelar
  starwars.cs, starwars2.cs  as outras 23 cenas de Star Wars
types/index.d.ts             tipos compartilhados
tests/spider.test.ts         testes da lógica (brain e sprite)
tests/overlay-check.ps1      checagem do overlay: sintaxe, compilação do C# e montagem das cenas
.github/workflows/ci.yml     CI: roda as duas checagens em cada pull request
```

## Configuração

O comportamento fino fica em constantes no começo de cada parte de `overlay/spider-overlay.ps1`, todas comentadas. Algumas:

| Constante | Padrão | Para quê |
|---|---|---|
| `$INPUT_ROWS` | 7 | Linhas no pé de cada painel onde a figura não para (no VS Code, mais as linhas que a própria figura ocupa) |
| `$BIG_WEB_EVERY_MS`, `$BIG_WEB_SPREAD_MS` | 8 min + até 12 min | Intervalo da teia ou cena na tela inteira |
| `$SHIP_OPACITY` | 0.18 | Transparência das cenas de Star Wars |
| `$SABER_OPACITY` | 0.32 | Transparência do sabre de luz |
| `$R2_QUIET_FROM_HOUR`, `$R2_QUIET_UNTIL_HOUR` | 20, 9 | Horário em que o R2-D2 fica mudo |

Depois de mudar o overlay, basta encerrar o processo `powershell.exe` dele. Uma sessão do Claude o abre de novo em alguns segundos.

## Desenvolvimento

- **Testes do mod** (lógica do `brain.ts` e do `sprite.ts`), com o Claude Code instalado:
  ```bash
  claude plugin validate .
  claude plugin test .
  ```
- **Checagem do overlay**, no Windows (ou no WSL, pelo `powershell.exe`): confere a sintaxe do script, compila cada arquivo C# e monta todas as cenas.
  ```bash
  powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/overlay-check.ps1
  ```
- **CI**: o GitHub Actions roda as duas coisas em cada pull request e em cada push na `main` (`.github/workflows/ci.yml`). As checagens não substituem olhar a tela: o lugar da figura só se confere com o overlay rodando.
- **Log do overlay**: `%TEMP%\claude-spider-overlay.log`, no Windows. Erros de compilação das partes em C# aparecem ali, e a forma volta para a mais simples.
- **C#**: as classes compilam com o compilador do .NET Framework que vem com o PowerShell 5.1, então valem as regras do C# 5. Não use interpolação de strings, membros com `=>` nem `out var`.

## Problemas conhecidos

- O primeiro uso de uma forma 3D ou cena leva de 1 a 2 segundos para montar.
- Fora do Windows com WSL, só o modo `terminal` está disponível.
- No herdr app, a posição depende de o overlay ter achado a janela do app. Logo depois de abrir o app, a figura pode levar alguns segundos para ir ao painel certo.

## Contribuindo

Contribuições são bem-vindas. Abra uma issue para relatar um problema ou sugerir uma ideia, ou mande um pull request:

1. Faça um fork e crie uma branch para a sua mudança.
2. Teste num ambiente real: o overlay só pode ser verificado olhando a tela. Diga no pull request em qual ambiente testou (tmux, herdr, VS Code, WSL puro).
3. Mantenha o estilo do código: comentários que explicam o porquê, constantes nomeadas no topo de cada parte e C# 5 nas classes do overlay.

## Licença

Domínio público, pela [Unlicense](LICENSE): use, copie, modifique e distribua como quiser, para qualquer fim, sem precisar pedir nem dar crédito.

Isso vale para o código deste repositório. Os nomes e personagens de Star Wars continuam sendo marcas dos seus donos (veja o aviso no topo).
