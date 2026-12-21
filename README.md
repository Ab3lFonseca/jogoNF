# Tycoon de Tecnologia Fiscal (título provisório)

Jogo 3D de simulação e gestão empresarial para Windows. Você funda uma software house de documentos
fiscais eletrônicos brasileiros e a transforma numa grande empresa de tecnologia fiscal.

**Estado atual:** protótipo jogável para testes na máquina do desenvolvedor (sem Steam). Já existem:
- o escritório 3D com funcionários animados;
- o backlog com prioridades;
- contratação, demissão e mudança de escritório;
- novas linhas de produto (NFC-e, NFS-e, CT-e, MDF-e, EFD, IBS/CBS) e investimentos em infraestrutura e treinamento;
- frente comercial: 5 segmentos de cliente, 3 planos, canais com custo por cliente (anúncios, contadores, feiras, ERPs, indicação) e retorno de cada um;
- clientes com satisfação, suporte com SLA e Notas Técnicas com prazo;
- alavancas para o 1º ano: medidor de carga, foco do fundador, limite de vendas com fila de espera, estagiário, freelancer e empréstimo;
- projetos internos de operação (base de conhecimento, testes, CI/CD, monitoramento, portal do cliente, acompanhamento fiscal), com efeito estimado e relatório de retorno, no painel Investir por frentes;
- investidor opcional com metas trimestrais e metas por fase, no painel Metas;
- finanças com folha, aluguel e impostos;
- salvamento.

Ainda faltam áudio, inglês, árvore de progressão e destinos para o caixa no fim de jogo.

## Como jogar

```powershell
.\Scripts\Build-Windows.ps1 -Configuration Development
.\Build\Windows\FiscalTycoon.exe
```

Controles:

| Ação | Comando |
|---|---|
| Mover a câmera | WASD ou setas |
| Girar a câmera | Q / E |
| Zoom | Roda do mouse |
| Arrastar a câmera | Botão do meio |
| Ver o que um funcionário faz | Clique nele |
| Pausar | Espaço |
| Velocidade | 1, 2, 3 |
| Salvar | F5 |
| Menu | Esc |

O jogo salva sozinho a cada fechamento de mês e ao sair. Os saves ficam em
`%USERPROFILE%\AppData\LocalLow\<empresa>\Fiscal Tycoon\saves`.

Teste automatizado da interface no executável: joga pela HUD, captura telas e reprova se houver erro no log.

```powershell
.\Scripts\Run-PlayTest.ps1
```

A janela abre na tela secundária, se houver. Relatório, log e capturas ficam em `Logs\playtest-<data>\`.

Os modelos 3D são CC0 (Kenney). Veja [CREDITS.md](CREDITS.md).

## Estrutura

```
Source/Game/       Projeto Unity (Assets/, Packages/, ProjectSettings/)
Documentation/     GDD, arquitetura, decisões
Scripts/           Automação de build (Build-Windows.ps1)
Installer/         Script Inno Setup (setup.iss). Saída em Installer/Output/ (fora do git)
Build/Windows/     Build gerada (fora do git)
.github/workflows/ CI
```

## Pré-requisitos de desenvolvimento

| Ferramenta | Uso | Obrigatória |
|---|---|---|
| Unity Hub + Unity 6 LTS, com o módulo *Windows Build Support (IL2CPP)* | Editor e build | Sim |
| Visual Studio com a carga *Desenvolvimento para desktop com C++* | Exigida pelo IL2CPP | Sim (release) |
| Git + Git LFS | Versionamento | Sim |
| Inno Setup 6 | Gerar o instalador | Só para o instalador |

## Testes do núcleo (sem Unity)

O núcleo da simulação (`Source/Game/Assets/_Project/Core`) é C# puro. Os mesmos arquivos são
compilados pela Unity e pelos projetos em `Source/DotNet`, que só referenciam os fontes:

```powershell
dotnet test Source/DotNet/Game.sln
```

O harness de balanceamento imprime a trajetória do primeiro ano por seed:

```powershell
dotnet test Source/DotNet/Game.sln --filter "FullyQualifiedName~BalanceHarness" --logger "console;verbosity=detailed"
```

## Como compilar a build Windows

```powershell
.\Scripts\Build-Windows.ps1                 # Release (IL2CPP) + testes + smoke test
.\Scripts\Build-Windows.ps1 -Installer      # idem + instalador em Installer\Output
.\Scripts\Build-Windows.ps1 -Configuration Development -SkipSmokeTest
```

| Código de saída | Significado |
|---|---|
| 0 | Sucesso |
| 10 | Pré-requisito ausente (Unity, módulo Windows/IL2CPP, .NET, Inno Setup, projeto) |
| 20 | Testes do núcleo falharam |
| 30 | Build Unity falhou (veja `Logs/build-*/unity-build.log`) |
| 40 | Arquivos da build ausentes ou inválidos |
| 50 | Smoke test do executável falhou |
| 60 | Instalador falhou |

Saídas: `Build/Windows/` (pasta completa do jogo: distribua a pasta, não só o `.exe`),
`Installer/Output/`, logs e manifesto com SHA-256 em `Logs/build-<data>/`.

> Estado (0.1.0, Unity 6000.7.1f1): o pipeline completo roda em `-Configuration Development` (Mono).
> Já foram verificados, fora do editor, a build, o smoke test do executável, o instalador, o jogo
> instalado (smoke test e abertura com janela) e a desinstalação. `Release` exige IL2CPP: instale o
> módulo *Windows Build Support (IL2CPP)* no Unity Hub e a carga *Desenvolvimento para desktop com
> C++* no Visual Studio.
>
> Testes do núcleo dentro da Unity (EditMode), em batchmode:
> `Unity.exe -batchmode -nographics -projectPath Source/Game -runTests -testPlatform EditMode -testResults Logs/editmode.xml`
>
> Instalar ou atualizar pacotes: edite a lista em `Assets/_Project/Editor/Bootstrap/PackageInstaller.cs`
> e rode `Unity.exe -batchmode -projectPath Source/Game -executeMethod Game.Editor.Bootstrap.PackageInstaller.Install`
> (sem `-quit`). Não edite `Packages/manifest.json` à mão.
>
> Ao commitar, todo arquivo novo em `Assets/` vai junto com o seu `.meta`.

## Stress test (navegação)

```powershell
.\Scripts\Run-StressTest.ps1                 # 300 agentes no executável já compilado
.\Scripts\Run-StressTest.ps1 -Agents 1000 -MinFps 60
```

Resultados e limitações: [Documentation/StressTest.md](Documentation/StressTest.md).

## Documentação

- [GDD](Documentation/GDD.md)
- [Arquitetura](Documentation/Arquitetura.md)
- [Decisões](Documentation/Decisoes.md)
- [Stress test](Documentation/StressTest.md)
