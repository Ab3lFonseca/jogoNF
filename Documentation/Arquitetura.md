# Arquitetura

> Versão 0.1 · Fase 0. Mudanças de arquitetura entram aqui, com a justificativa.

## 1. Princípios

1. **O núcleo de simulação é C# puro.** O assembly `Game.Core` não referencia `UnityEngine`, e o compilador garante isso via assembly definition (`noEngineReferences: true`).
   - **Por quê:** testável sem a engine, determinístico, rápido para rodar anos de jogo em testes de balanceamento e portável caso a engine mude.
2. **A apresentação só observa e comanda.** A Unity lê estado e eventos do núcleo e envia comandos. Ela nunca altera o estado diretamente.
3. **Data-driven.** Cargos, móveis, tecnologias, eventos, documentos fiscais e perfis de cliente são *definições* (dados), não código.
4. **O save contém só o estado do núcleo**, em DTOs versionados. O mundo 3D é reconstruído a partir dele.
5. **Sem singletons globais.** As dependências são compostas numa raiz (VContainer na camada Unity).

## 2. Camadas e assemblies

```
Game.Presentation (Unity)  ──► Game.Application ──► Game.Core
Game.Infrastructure (Unity/IO) ──► Game.Application ──► Game.Core
Game.Core.Tests ──► Game.Core          (EditMode, NUnit)
Game.PlayMode.Tests ──► todos           (PlayMode)
```

| Assembly | Conteúdo | Referencia Unity? |
|---|---|---|
| `Game.Core` | Kernel (relógio, eventos, comandos, RNG, IDs) + sistemas de simulação | **Não** |
| `Game.Application` | Casos de uso, queries, composição dos sistemas | Não |
| `Game.Infrastructure` | Save em disco, config, localização, build info | Sim |
| `Game.Presentation` | Mundo, personagens, câmera, construção, interface (ViewModels) | Sim |
| `Game.Bootstrap` | Composição raiz, cena de boot, smoke test | Sim |

## 3. Kernel do núcleo

- **`SimulationClock`**: passo fixo de 1 minuto de jogo. A velocidade (pausa, 1×, 2×, 4×) vem de fora. Calendário próprio (dia, mês, ano), independente de `DateTime`.
- **`ISimulationSystem`**: `void Tick(in TickContext ctx)`. Ordem explícita e fixa, registrada na composição.
- **`EventBus`**: eventos de domínio tipados (`struct`), publicados durante o tick e entregues **ao fim do tick**. Isso evita reentrância e ordem implícita.
- **`CommandBus`**: comandos do jogador validados antes de aplicar. Retornam `CommandResult` com erro tipado (nada de exceção para fluxo normal).
- **`DeterministicRandom`**: RNG semeado (xorshift ou PCG) salvo no save, o que torna bugs e balanceamento reproduzíveis.
- **`Money`**: valor em **centavos (`long`)**. Nunca `float` para dinheiro.

## 4. Comunicação entre sistemas

| Necessidade | Mecanismo | Exemplo |
|---|---|---|
| Jogador age | Comando | `HireCandidate`, `AcceptContract`, `SetTaskPriority` |
| Sistema reage a fato ocorrido | Evento de domínio | Suporte reage a `ReleaseShipped`; Reputação reage a `SlaBreached` |
| Consulta síncrona entre sistemas | Interface de leitura | Financeiro consulta `IPayrollSource` |
| Interface exibe | Query + evento | ViewModel assina `CashChanged` |

**Fluxo da Nota Técnica (exemplo):**
`RegulationSystem` publica `RegulationAnnounced` → `ProjectSystem` cria épico obrigatório →
`DevelopmentSystem` consome horas de trabalho → na vigência, `RegulationSystem` publica
`RegulationEffective` → `ClientSystem` marca clientes sem a versão como "rejeitando" →
`SupportSystem` gera chamados → `ReputationSystem` e `ContractSystem` (churn) → `FinanceSystem`.

**Implementado hoje (2026-12-20, versão simplificada do fluxo acima).** Ordem fixa em `Simulation.cs`:
`WorkSystem` (trabalho, maior prioridade primeiro) → `RegulatorySystem` (publica NTs, detecta entrega,
vigência e atraso) → `BacklogGenerationSystem` (bugs diários e pedidos mensais de clientes) →
`ClientSystem` (aquisição por canal, segmento e plano; módulos adicionais; feiras; custo diário de anúncios e parceria) → `InfrastructureSystem`
(incidentes quando a carteira passa da capacidade) → `RecruitmentSystem` (candidatos: renovação às segundas,
expiração diária) → `MoraleSystem` (clima na virada do mês, moral diária e pedidos de demissão) → `CustomerSuccessSystem` (satisfação diária e churn no 1º minuto do mês) → `FinanceSystem` → `InvestorSystem` (meta na virada do trimestre, depois do fechamento) → `CompanyGoalSystem` (metas por fase, 1× por dia)
(fechamento: impostos, aluguel, infraestrutura, benefícios e folha com encargos). O churn roda antes do fechamento, então quem cancela não paga o mês.
Desde 2026-12-20 há chamados de suporte por cliente, com SLA (`BacklogGenerationSystem` abre, `WorkSystem`
resolve, `CustomerSuccessSystem` penaliza o atraso). Comandos do jogador (`HireCandidateCommand`,
`FireEmployeeCommand`, `UpgradeOfficeCommand`, `SetTaskPriorityCommand`, `StartProductLineCommand`,
`SetAdBudgetCommand`, `SetAccountantPartnershipCommand`, `RegisterFairCommand`, `SetPlanOfferedCommand`, `TrainEmployeeCommand`, `UpgradeInfraCommand`,
`SetEmployeeRoleCommand`, `AdjustSalaryCommand`, `SetBenefitCommand`) rodam fora do tick e publicam
seus eventos na hora (`Simulation.PublishNow`).
As regras comerciais ficam em `Commercial` (funções puras sobre o estado: origens de interessados, conversão por plano, CAC,
datas de feira). A interface e a simulação usam as mesmas funções, então a estimativa mostrada é a que os sorteios seguem.
As regras de papéis, moral, salário de mercado e benefícios ficam em `People`, também em funções puras usadas pela interface.
Linhas de produto não têm estado próprio: a linha está lançada quando seu Id está em `Product.Features` e em
desenvolvimento enquanto existir a tarefa aberta de mesmo `DefinitionId` (`ProductLines`). Assim a tarefa
reaproveita o fluxo normal de trabalho e lançamento, e o save só guarda os módulos contratados por cliente.
Os sistemas leem o estado uns dos outros por funções estáticas puras (ex.: `RegulatorySystem.IsNonCompliant`),
e o barramento de eventos serve à apresentação e aos relatórios.

## 5. IA dos funcionários (duas camadas)

1. **Decisão (núcleo):** Utility AI escolhe a próxima atividade (trabalhar na tarefa X, atender chamado, café, banheiro, reunião, ir embora) com base em necessidades (energia, foco, moral), prioridades do departamento, habilidades e personalidade.
2. **Execução (apresentação):** máquina de estados por atividade (deslocar → reservar objeto → usar → liberar), com NavMesh e reserva de "smart objects" (mesa, cadeira, cafeteira).

O núcleo simula o progresso mesmo sem a apresentação. A posição 3D é cosmética, exceto pela ocupação de objetos, que o núcleo controla.

**Implementado hoje (2026-12-20, camada jogável mínima, `Bootstrap/Presentation`):**

| Classe | Papel |
|---|---|
| `GameController` | Relógio (pausa, 1×, 2×, 4×; noites e fins de semana 6× mais rápidos), ligação com o barramento, menus, salvamento |
| `GameHud` | UI Toolkit montada em código: barra superior, alerta fiscal, 8 painéis, notificações, cartão do funcionário selecionado, menus |
| `OfficeBuilder` | Monta o escritório do nível atual (mesas = capacidade, copa, descanso, quadro com a NT da vez) e gera o NavMesh |
| `EmployeeDirector` / `EmployeeAvatar` | Um avatar por funcionário: chega às 9h, senta na mesa se tem tarefa, vai ao café com energia baixa, sai às 18h |
| `CameraRig` | Visão de deus com pan, giro em passos de 45° e zoom |
| `PlayTestRunner` | `--play-test`: joga pela mesma API dos botões, captura telas e reprova se houver erro no log |

A fonte da interface é a Inter, em `Resources/UI/Fonts`, gerada por `Editor/Bootstrap/FontSetup.cs` e aplicada em `Game.uss`.

Os painéis só são reconstruídos quando muda a "chave de estrutura" (ids, prioridades, responsáveis); fora isso,
barras e textos são atualizados no lugar, para não destruir um botão no meio de um clique. A camada 1 (Utility AI)
ainda não existe: o avatar só reflete o estado do núcleo.

## 6. Save/load

- Arquivo JSON (System.Text.Json se estiver disponível no runtime da Unity; senão, `Newtonsoft.Json` via pacote oficial `com.unity.nuget.newtonsoft-json`) com `schemaVersion`.
- Migrações encadeadas `v1 → v2 → …`, testadas com saves de fixture. Ficam em
  `Infrastructure/Save/SaveMigrations.cs` e são registradas por padrão no `JsonSaveSerializer`. Esquema atual: **v9**
  (v1→v2 acrescenta satisfação de clientes, prioridade e origem das tarefas, Notas Técnicas, agenda do fisco e
  contador de churn; v2→v3 acrescenta nível de escritório, candidatos, data de contratação, cliente do chamado e
  data de conclusão das tarefas; v3→v4 acrescenta nível de infraestrutura, campanha de marketing, último
  treinamento e módulos contratados por cliente; v4→v5 acrescenta foco do fundador, limite de vendas e fila de
  espera, empréstimo, estagiário com fim de contrato e prazo de entrega da tarefa terceirizada; v5→v6 acrescenta projetos de operação concluídos e o relatório de retorno; v6→v7 acrescenta segmento, plano e canal
  por cliente, planos à venda, canais com gasto e resultado, feiras e fila de espera detalhada, e troca a campanha única em andamento pelos contatos de uma feira até a mesma data; v7→v8 acrescenta papel e moral dos funcionários, papel dos candidatos e benefícios; v8→v9 acrescenta investidor, perda do comando e metas por fase cumpridas). Uma migração publicada nunca é alterada: cria-se a próxima.
- Slot único `slot1`, com salvamento automático a cada fechamento de mês e ao fechar o jogo. O teste automatizado
  da interface usa o slot `playtest`.
- Escrita atômica: grava `arquivo.tmp`, valida e renomeia. Mantém um `.bak` do save anterior.
- Local: `Application.persistentDataPath/saves/` (nunca na pasta de instalação).

## 7. Build e entrega

- Windows 64 bits, backend **IL2CPP** nas builds de release e Mono nas builds de desenvolvimento.
- `Scripts/Build-Windows.ps1` chama a Unity em batchmode com o método `Game.Editor.Build.BuildPipelineCli.BuildWindows`.
- Versão: arquivo `VERSION` (SemVer) + hash curto do git + data UTC, gravados em `PlayerSettings.bundleVersion` e em `StreamingAssets/build_info.json`.
- **Smoke test:** o executável aceita `--smoke-test`. Ele cria uma campanha, avança dias, salva, carrega, compara o estado, grava um relatório e sai com código 0 (sucesso) ou ≠ 0 (falha).
- Instalador: Inno Setup (`Installer/setup.iss`).

## 8. O que **não** vamos usar (por enquanto) e por quê

- **DOTS/ECS:** a escala esperada (≤ 400 NPCs) não justifica a complexidade. O gargalo real será animação e skinning.
- **ScriptableObject como event bus global:** acoplamento invisível que não escala.
- **Unity AI / MCP oficial:** exige assinatura paga. O plugin oficial de skills cobre o necessário.
