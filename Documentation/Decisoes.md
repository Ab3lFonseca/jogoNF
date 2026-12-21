# Registro de decisões

| Data | Decisão | Alternativas consideradas | Motivo |
|---|---|---|---|
| 2026-12-19 | Unity 6 LTS + C# + URP | Godot 4 (C#), Unreal 5 | Interface de gestão densa, ecossistema de assets, tooling de IA; o núcleo em C# puro mitiga o risco de fornecedor |
| 2026-12-19 | Visão de deus + fundador como funcionário especial | Avatar controlável, híbrido | Menor custo, escala para dezenas de funcionários, padrão do gênero |
| 2026-12-19 | Só PC/Steam | Console, mobile | Interface densa com mouse; metas de performance realistas para dev solo |
| 2026-12-19 | Solo + Claude, sem verba para assets | Pacotes pagos | Restrição do projeto. Arte low-poly com paleta em atlas, assets CC0 verificados |
| 2026-12-19 | pt-BR + inglês no lançamento | Só pt-BR | Localização estruturada desde o início |
| 2026-12-19 | Realismo fiscal alto no conteúdo, abstrato na operação | Realismo leve | Diferencial do jogo sem virar burocracia |
| 2026-12-19 | Build Windows x64 executável + instalador Inno Setup obrigatórios | — | Requisito de entrega |
| 2026-12-19 | IL2CPP nas builds de release (proposta, aguarda confirmação) | Mono | Desempenho; não exige .NET na máquina do jogador |
| 2026-12-20 | Alvo imediato: jogável na máquina do desenvolvedor, sem Steam | Preparar Steam já | Decisão do usuário; não há conta Steam |
| 2026-12-20 | Modelos CC0 da Kenney (Furniture Kit, Mini Characters), adaptados por script | Blender, modelos pagos, gerar proceduralmente | CC0 dispensa atribuição e permite modificar; sem Blender instalado, a adaptação é feita por `PresentationSetup` (escala métrica, pivô na base, paleta própria, telas acesas, colisores, Animator) |
| 2026-12-20 | HUD em UI Toolkit montada em código, sem UXML | uGUI, UXML + bindings | Conteúdo quase todo dinâmico; um só lugar para ler; UI Toolkit é a recomendação atual da Unity para runtime |
| 2026-12-20 | Slot único com salvamento automático no fechamento do mês | Vários slots | Simples para a fase de testes; vários slots ficam para depois |
| 2026-12-20 | Imposto simplificado: 6% sobre a receita (Simples Nacional, Anexo III, 1ª faixa) | Faixas progressivas, Fator R | Ordem de grandeza correta sem a complexidade das faixas; refinar quando houver tela fiscal da própria empresa |

## Achados do spike (Fase 0)

- 2026-12-20: o harness de balanceamento (3 seeds, 1 ano) mostrou que a configuração padrão está fácil demais. O MVP sai em ~17 dias úteis, o fundador fica ocioso a partir de fevereiro (backlog vazio), não há churn, bugs nem concorrência, e todas as seeds terminam o ano com caixa crescente. Corrigir na Fase 1: backlog contínuo (bugs, pedidos de cliente, Notas Técnicas), churn ligado à qualidade e à reputação, e custos que escalam.

- 2026-12-20: stress test de navegação (detalhes em `StressTest.md`). 300 agentes rodaram a 801 FPS médios (1% low 241) e 1000 agentes a 320 (1% low 197), numa i5-12400F com RTX 3060, em Development/Mono, no Built-in RP. Navegação não é gargalo; o risco de performance está em arte, animação e UI.
- 2026-12-20: o projeto Unity foi criado em batchmode sem template e estava no **Built-in Render Pipeline**, não em URP como decidido. Resolvido no mesmo dia (ver abaixo).

- 2026-12-20: **migração para URP feita** (URP 17.7.0). `UrpSetup` (Editor, batchmode) cria `Settings/Rendering/URP_PC` com o Universal Renderer, atribui nas Graphics Settings e nos 6 níveis de qualidade e verifica o estado salvo. O projeto não tinha materiais, shaders custom, PPv2, luz baked nem probes, então não havia nada a converter.
- 2026-12-20: achado da migração: `GameObject.CreatePrimitive` usa o material padrão do pipeline, que o stripping remove da build, e a cena saiu magenta. Regra: geometria criada em runtime usa material de projeto explícito (`Resources/Materials/Proto_*`), nunca o padrão. O stress test reprova se o material ou o shader faltar, e gera uma captura de tela que deve ser conferida.

- 2026-12-20: backlog contínuo, Nota Técnica, satisfação e churn implementados no núcleo (save v2). O harness (5 seeds, 2 anos, jogador passivo) mostra:
  - **Ciclos de crescimento e queda.** A carteira chega a cerca de 40–50 clientes. Aí os bugs gerados mais as NTs passam a capacidade do fundador sozinho, os bugs se acumulam, a satisfação de todos cai junto e há ondas de churn (até 30 cancelamentos num trimestre).
  - **As NTs nunca venceram** com o jogador passivo: a prioridade padrão põe o fisco na frente. O risco só aparece se o jogador priorizar features comerciais.
  - **O caixa continua só crescendo** (R$ 50–86 mil em 2 anos), porque ainda não há onde gastar.
  - **Conclusão:** o teto de capacidade é o pilar "Crescer dói" funcionando. A próxima mecânica é **contratação** (capacidade e gasto de caixa). Depois dela, rebalancear e dar a cada cliente uma tolerância própria, para que o churn não seja tão correlacionado.

- 2026-12-20: contratação, escritório em 5 níveis, chamados de suporte com SLA, encargos e impostos implementados (save v3). Rebalanceamento: aquisição de clientes passa a escalar com a reputação, mensalidades de R$ 150–400 e reputação por indicação quando a satisfação média é ≥ 70. Antes disso, uma contratação custava cerca de R$ 7,8 mil/mês contra uma margem total de cerca de R$ 7 mil, e contratar nunca valia a pena. O harness agora mostra:
  - **Gestor automático (3 anos, 5 seeds):** termina com 140–250 clientes, 3–4 pessoas, sala comercial e R$ 137–478 mil em caixa. No 1º ano a satisfação despenca enquanto o fundador está sozinho, depois vêm ondas de churn. Nenhuma NT venceu.
  - **Jogador passivo (2 anos):** estagna em 13–28 clientes, com churn alto.
  - **Pendência:** no fim do 3º ano o caixa acumula sem ter onde gastar. Faltam destinos para o dinheiro (marketing, treinamento, benefícios, produtos novos).
- 2026-12-20: armadilha de começo de jogo. Contratar e mudar de escritório no dia 1, sem produto no mercado, leva à falência antes da 1ª Nota Técnica (R$ 20 mil iniciais contra cerca de R$ 13 mil/mês de custos). É a consequência pretendida de uma decisão ruim, mas o primeiro jogo de quem testa pode acabar assim. Os painéis mostram custos e aluguel antes da decisão. O smoke test passou a fazer essas ações no fim, com aporte de caixa só no teste, porque ele valida comandos e save, não balanceamento.
- 2026-12-20: destinos para o caixa e progressão de produto (save v4): linhas de produto, marketing, treinamento e infraestrutura. As linhas mais caras exigem escritório maior, então mudar de escritório passa a ser uma decisão de produto, não só de lotação. O gestor do harness passou a investir (infraestrutura antes de lotar, uma linha por vez, campanha e treino só com 4 meses de custo fixo de reserva) e a mudar de escritório para destravar a próxima linha. Resultado (3 anos, 5 seeds):
  - NFC-e e NFS-e saem no 2º ou no começo do 3º ano. CT-e, MDF-e, EFD e IBS/CBS saem no 3º; 4 a 6 linhas são iniciadas, conforme o seed.
  - O jogo termina com 376–628 clientes, 0,7–1,5 módulo por cliente, 4–7 pessoas, receita de R$ 125–272 mil/mês e R$ 350–720 mil em caixa.
  - Nenhum incidente de infraestrutura, porque o gestor migra antes de lotar. O teste unitário cobre a queda.
  - A adoção de módulos começou em 0,3%/dia com 35% na assinatura e saía em 2,7 módulos por cliente, forte demais. Ficou em 0,12%/dia e 25%.
  - **Pendência:** o caixa ainda acumula no 3º ano (R$ 350–720 mil). Faltam destinos recorrentes de fim de jogo: benefícios e salários, concorrentes, eventos.
  - **Não resolvido:** a crise do 1º ano, quando o fundador sozinho afoga com cerca de 40–60 clientes. O gestor não contrata porque exige 3 meses de reserva, e um jogador humano provavelmente contrataria antes.
- 2026-12-20: Fase A do plano do 1º ano (save v5): medidor de carga, foco do fundador, limite de vendas com fila de espera, estagiário, freelancer e empréstimo. O harness ganhou um gestor que usa as alavancas, e o critério do plano virou teste: com elas, a pior satisfação média do 1º ano fica em 64–72 nos 5 seeds; o mesmo gestor sem elas cai para 5–10, com 79–102 cancelamentos. O que mais pesou foi contratar quando a receita já paga a folha nova (1 mês de reserva em vez de 3), financiado por empréstimo quando a carga passa de 80%. O gestor nunca precisou do freelancer. A pendência "crise do 1º ano" do item acima fica resolvida no harness; falta confirmar jogando.
- 2026-12-20: no primeiro play-test da Fase A, todo o texto da UI saiu corrompido (glifos gigantes e sobrepostos), já no menu, que não mudou. A segunda execução do mesmo executável saiu correta. Na execução ruim a janela abriu com 1600×887 em vez de 1600×900. Hipótese não confirmada: atlas dinâmico de fontes do UI Toolkit invalidado no D3D12 durante o redimensionamento inicial. **Pendente:** reproduzir; se repetir, testar com `-force-d3d11` e com atlas estático.
  - 2026-12-20, tentativa de reprodução: 3 execuções normais saíram corretas (1600×900). Em mais 2, a janela foi redimensionada à força 1 s e 3 s depois de abrir: terminaram em 1600×887, como na execução ruim, e o texto saiu correto. **O redimensionamento sozinho não reproduz o defeito**, e a hipótese acima perde força. Segue sem causa conhecida: 1 ocorrência em 7 execuções.
- 2026-12-20: a captura do menu feita aos 1,5–3 s após abrir saiu escura. Era o fade da splash "Made with Unity", obrigatória na licença Personal, e não um defeito.
- 2026-12-20: Fase C, comercial (save v7), com as escolhas do usuário: 5 segmentos e 3 planos de preço fixo. Canais com custo, atribuição e CAC no lugar da campanha única. Calibração em 40 seeds em vez de 5, para não ajustar a economia a poucos casos: caixa final mediano de R$ 3,07 milhões (Fase B: R$ 3,13 milhões). Detalhes em `Plano-Inicio-e-Investimentos.md`, seção 9.
- 2026-12-20: painel longo espremia a barra superior e o cabeçalho (o flexbox distribuía a falta de espaço entre todos). Corrigido em `Game.uss` com base zero no corpo e na área de rolagem.
- 2026-12-20: Fase D, pessoas (save v8): papéis, moral, benefícios, reajuste, pedidos de demissão e equipe de vendas. Os papéis entraram seguindo a recomendação do plano. A primeira calibração premiava ignorar a equipe; o clima na reputação foi criado para inverter isso. Detalhes e limitações em `Plano-Inicio-e-Investimentos.md`, seção 10.
- 2026-12-20: fonte própria na interface, Inter 4.1 (OFL). Sem ela, a UI usava a que encontrasse no Windows, e a aparência mudava entre execuções (ora parecida com Segoe UI, ora com Arial). Gerada por `FontSetup`; o play test reprova se algum texto usar outra fonte ou não for desenhado.
  - O atlas é dinâmico: o Advanced Text Generator da Unity 6000.7 não aceita atlas estático, e com ele nenhum texto aparecia.
  - Três execuções seguidas saíram iguais. **Não prova** que o texto corrompido (1 ocorrência, sem causa conhecida) foi resolvido, porque o atlas continua dinâmico.
- 2026-12-20: testes que abrem janela rodam na tela secundária, a pedido do usuário. `Run-PlayTest.ps1` e `Run-StressTest.ps1` usam `SecondaryScreen.ps1`; sem segunda tela, a janela abre na principal.
- 2026-12-20: Fase E, investidor e metas (save v9), com as escolhas do usuário: investidor opcional, pressão que escala até a perda do comando e metas por fase com recompensa. Há dois fins de jogo: falência e perda do comando; `Simulation.IsGameOver` cobre os dois. Detalhes e limitações em `Plano-Inicio-e-Investimentos.md`, seção 11.
- 2026-12-20: o "Resultado projetado" do painel Finanças não descontava o imposto listado logo acima. Corrigido: usa a mesma conta que o investidor avalia.

## Pendentes
- Texto da UI corrompido de forma intermitente no executável (visto 1 vez em 2 execuções; ver 2026-12-20). A fonte própria pode ter resolvido; observar.
- Dar utilidade clara ao dinheiro do investidor para quem joga bem (ver limitações da Fase E).
- Modelo comercial (sugestão: premium na Steam).
- Destinos recorrentes para o caixa no fim de jogo: concorrentes, eventos. Linhas de produto, marketing, treinamento, infraestrutura, benefícios e salários já existem e não bastaram.
- Pressão de moral para quem já cuida da equipe, e medir o valor do papel DevOps (o gestor do harness quase não o usa).
- Crise do 1º ano com o fundador sozinho (ver achado acima).
- Camada de decisão dos funcionários (Utility AI); hoje o avatar só espelha o núcleo.
- Áudio (nenhum som ainda) e localização em inglês (os textos estão centralizados em `Presentation/Texts.cs`).
- Assets URP por nível de qualidade (hoje todos usam `URP_PC`).
- Meta de FPS no hardware-alvo mínimo (proposta: 60 FPS médios e 1% low ≥ 45 em 1080p, GPU classe GTX 1650).
- Confirmar IL2CPP para release e instalar o módulo e a carga C++ do Visual Studio.
