# Plano: 1º ano e investimentos

Data: 2026-12-20. Status: **Fases A e B implementadas** (save v6; resultados nas seções 7 e 8). Fases C–E continuam como proposta.

## 1. Diagnóstico do 1º ano (medido nos parâmetros atuais)

As contas abaixo usam os valores de `SimulationConfig.cs` e conferem com o harness: o colapso vem por volta de junho do 1º ano, com 40–58 clientes.

### Demanda por cliente, em pontos de trabalho por semana

| Origem | Conta | Pontos/semana |
|---|---|---|
| Chamados | 0,02/dia × 7 × 75 pts | ≈ 10,5 |
| Bugs | 0,01/dia × 7 × 190 pts | ≈ 13,3 |
| **Total por cliente** | | **≈ 24** |

### Demanda fixa (não depende da carteira)

| Origem | Pontos/semana |
|---|---|
| Bugs base | ≈ 40 |
| Pedidos de clientes | ≈ 58 |
| Notas Técnicas (média; na prática vêm em picos com prazo) | ≈ 65 |
| **Total** | **≈ 160** |

### Quando o fundador satura

- O fundador tem habilidade 40 e rende cerca de 810 pontos por semana, já descontada a energia.
- Ele satura com **(810 − 160) / 24 ≈ 27 clientes**.
- Com reputação 10–20, entram cerca de 10 clientes por mês. Então ele chega a 27 clientes perto do 3º mês de vendas.

### Quando dá para contratar

- Um dev de habilidade ~50 custa cerca de R$ 7 mil por mês (salário + 35% de encargos + estrutura).
- A mensalidade média é R$ 275, com 6% de imposto. O custo fixo é de cerca de R$ 4,5 mil por mês.
- Para bancar essa contratação sem queimar caixa, são precisos **cerca de 45 clientes**.

### Conclusão

Entre 27 e 45 clientes existe um **vale da morte estrutural**:

- o fundador já não dá conta da carga;
- a receita ainda não paga a primeira contratação;
- o jogador não tem nenhuma alavanca, porque a captação é passiva e não dá para frear.

O problema é de design, não do gestor automático. Um jogador humano cairia no mesmo vale, só que um pouco depois, porque talvez contratasse queimando o caixa inicial.

## 2. O que jogos do gênero fazem

**Fonte:** conhecimento geral dos jogos, **não verificado nesta sessão**. Confirmar antes de citar publicamente.

| Padrão | Onde aparece | Ideia para nós |
|---|---|---|
| Crescimento puxado pelo jogador, não empurrado | Game Dev Tycoon (o próximo jogo só começa quando você decide) | Alavancas para frear vendas: preço, lista de espera |
| Renda alternativa no começo | Contratos em Game Dev Tycoon, Software Inc. e Mad Games Tycoon | Projetos de implantação e consultoria fiscal avulsos, pagos à vista |
| Crédito | Empréstimos em Two Point Hospital e Big Ambitions; investidores em Startup Panic | Empréstimo com juros; investidor anjo com participação e metas |
| O dono trabalha com as próprias mãos | Big Ambitions (você atende na loja no início) | Foco do fundador: desenvolver, atender suporte ou vender |
| Preço como alavanca de demanda | Two Point Hospital (preço do tratamento afeta fluxo e reputação) | Planos e preço ajustáveis |
| Fila visível antes da crise | Two Point Hospital (filas, avisos de espera) | Medidor de carga e capacidade, com aviso antes de saturar |
| Funções na equipe | Software Inc., Startup Panic, Two Point Hospital | Papéis dev, suporte, vendas e devops, com rendimento diferente por tipo de tarefa |
| Melhorias que reduzem custo de operar | Salas e itens que aceleram o atendimento (Two Point); servidores e manutenção (Software Inc.) | Melhorias de operação construídas pela equipe |
| Objetivos guiando a fase | Estrelas e objetivos (Two Point); dicas (Game Dev Tycoon) | Metas por fase no 1º ano |

## 3. Proposta para o 1º ano

**Objetivo:** o vale entre 27 e 45 clientes continua existindo, porque é a tensão do jogo, mas o jogador o vê chegar e tem 3 ou 4 formas de atravessá-lo, cada uma com custo.

1. **Medidor de carga** (barra superior e Backlog).
   - Mostra a demanda semanal estimada contra a capacidade da equipe, e em quantos clientes a equipe satura.
   - Alerta a partir de 80%.
2. **Foco do fundador.**
   - Opções: Desenvolver (padrão), Suporte e Vendas.
   - Em Suporte, ele pega chamados primeiro e rende 1,5× neles.
   - Em Vendas, os clientes por dia sobem e ele não desenvolve.
3. **Frear vendas.**
   - Lista de espera: limite de novos clientes por mês, que o jogador define.
   - Quem espera demais desiste e custa um pouco de reputação.
4. **Mão de obra barata.**
   - Estagiário: R$ 1,5–2 mil, habilidade 15–30, meio período, sem encargos de CLT, contrato de 6 a 12 meses.
   - Freelancer: paga-se à vista para concluir uma tarefa específica (custo por ponto). Não ocupa mesa.
5. **Dinheiro de fora.**
   - Empréstimo para capital de giro: até R$ 50–80 mil, juros mensais e parcelas fixas. Não pagar leva à falência.
   - Projetos de implantação e consultoria antes do MVP: contratos avulsos de R$ 3–8 mil que consomem pontos da equipe.
6. **Metas do 1º ano.** Exemplos: lançar o MVP, chegar a 20 clientes, entregar a 1ª NT no prazo, primeira contratação. Cada meta dá uma recompensa pequena de reputação.

**Critério de aceite no harness:** criar um cenário de "gestor competente", que usa as alavancas.

| Cenário | Meta |
|---|---|
| Gestor competente | Satisfação média nunca abaixo de 50 no 1º ano, em 5 seeds |
| Jogador passivo | Continua sofrendo (o desafio existe) |

## 4. Investimentos mais elaborados

**Problema atual:** quatro botões soltos, sem retorno visível, sem escolha entre alternativas e sem ligação entre si.

**Proposta:** organizar em frentes, cada investimento com efeito estimado **calculado sobre o estado atual** e retorno realizado num relatório.

### 4.1 Comercial (trazer clientes)

- **Segmentos de cliente:** Varejo, Serviços, Indústria, Transporte e Escritórios contábeis.
  - Cada linha de produto atrai segmentos: NFC-e o varejo, CT-e e MDF-e o transporte, NFS-e os serviços, EFD a indústria.
  - Os escritórios contábeis trazem carteiras inteiras.
- **Canais com custo por cliente (CAC), saturação e atribuição:**
  - indicação (grátis, depende da satisfação);
  - anúncios digitais (paga por resultado, com rendimento decrescente);
  - parceria com contadores (mensalidade fixa, traz clientes de vários segmentos);
  - feiras do setor (eventos com data no calendário);
  - equipe de vendas (papel de funcionário);
  - integração com ERPs parceiros (projeto da equipe, canal permanente).
- **Planos e preço:** Básico, Pro e Empresarial. Preço maior traz menos clientes, mais receita e exige mais suporte.
- O painel mostra o CAC de cada canal, os clientes trazidos e o tempo para o canal se pagar.

### 4.2 Operação (reduzir o custo de servir)

São **projetos internos**: custam caixa e pontos da equipe, como as linhas de produto. Atacam direto a conta do vale da morte.

| Melhoria | Efeito |
|---|---|
| Base de conhecimento | −20% de chamados |
| Portal do cliente | −15% de chamados, +satisfação |
| Testes automatizados | −25% de bugs |
| CI/CD | Entregas mais rápidas, +reputação por lançamento |
| Monitoramento | Avisa e reduz incidentes de infraestrutura |
| Acompanhamento fiscal | Assinatura mensal que avisa a NT antes de ser publicada (+dias de prazo) |

A infraestrutura atual entra aqui.

### 4.3 Pessoas

- Treinamento por trilha (fiscal, desenvolvimento, suporte). A trilha fiscal faz render mais nas NTs.
- Benefícios: vale-refeição, plano de saúde, home office. São custo mensal por pessoa e afetam energia e retenção.
  - **Depende de um sistema de moral e pedidos de demissão, que não existe hoje.**
- Papéis de funcionário: dev, suporte, vendas e devops.

### 4.4 Financeiro

- Empréstimo (já citado no 1º ano).
- Investidor anjo e rodada seed:
  - dinheiro em troca de participação, com metas trimestrais;
  - descumprir metas gera pressão, por exemplo cortar custos ou trocar a diretoria (fim de jogo).
  - **Muda o tom do jogo; é decisão sua.**

### 4.5 Transparência

- Todo card mostra o efeito estimado agora. Exemplo: "Base de conhecimento: −2,1 chamados por semana ≈ 160 pontos liberados ≈ 0,2 pessoa".
- Relatório mensal: retorno realizado de cada canal, módulo e melhoria.

## 5. Ordem sugerida

| Fase | Conteúdo | Por quê |
|---|---|---|
| A | Medidor de carga, foco do fundador, lista de espera, estagiário, freelancer, empréstimo, cenário do harness | Resolve o 1º ano sem decisões abertas |
| B | Melhorias de operação como projetos internos, com efeito estimado e relatório | Dá escolha real entre "crescer" e "aguentar crescer" |
| C | Segmentos, canais com CAC e atribuição, planos e preço; linhas de produto ligadas a segmentos | Marketing com estratégia, não só "botão de leads" |
| D | Papéis de funcionário; benefícios com moral e retenção | Maior mudança no `WorkSystem`; precisa de moral |
| E | Investidor com participação e metas; metas por fase | Depende das decisões abaixo |

Cada fase fecha como as anteriores: testes, harness, build, smoke test, play-test e docs, com save versionado e migração.

## 6. Decisões em aberto

1. **Investidor com participação:** decidido em 2026-12-20: entra, mas é opcional, com pressão que escala até a perda do comando. As metas por fase dão recompensa e não bloqueiam nada. Ver seção 11.
2. **Papéis de funcionário** (dev, suporte, vendas, devops): **entraram na Fase D** (seção 10), seguindo a recomendação deste plano.
3. **Segmentos de cliente:** decidido em 2026-12-20: entram os 5 da seção 4.1. Ver seção 9.
4. **Preço:** decidido em 2026-12-20: 3 planos com preço fixo; o jogador escolhe quais vender. Ver seção 9.

## 7. Fase A: resultado (2026-12-20)

**Implementado (save v5, migração v4→v5):**

| Alavanca | Como ficou |
|---|---|
| Medidor de carga | Barra superior ("Carga") e painel Clientes: demanda semanal estimada ÷ capacidade, e até quantos clientes a equipe atual aguenta. Amarelo a partir de 80%, vermelho a partir de 100%. O Backlog mostra a fila em semanas de trabalho. |
| Foco do fundador | Painel Equipe. Suporte: chamados primeiro e 1,5× de rendimento neles. Vendas: +0,3 cliente/dia e nenhuma tarefa. |
| Limite de vendas | Painel Clientes. Quem passa do limite vai para a fila (até 30) e entra no mês seguinte, antes dos novos. Na virada do mês, metade da fila desiste; a cada 4 desistências, −1 de reputação. |
| Estagiário | 1 candidato por leva: bolsa R$ 1.500–2.000 + R$ 200 de estrutura, sem encargos nem rescisão, habilidade 15–30, rende 50%, +2 de habilidade por mês (até 60), contrato de 365 dias. |
| Freelancer | Botão "Freela" no Backlog: R$ 4 por ponto restante, pagos na hora; entrega em ceil(pontos ÷ 400) dias; até 3 ao mesmo tempo; o MVP não pode ser terceirizado. |
| Empréstimo | Painel Finanças: limite de R$ 30 mil + 4× a receita do mês (máx. R$ 80 mil), 2,5% ao mês, 12 parcelas Price descontadas no fechamento, quitação antecipada pelo saldo. |

**Critério de aceite no harness (1º ano, 5 seeds):**

| Cenário | Pior satisfação média | Cancelamentos no 1º ano |
|---|---|---|
| Gestor com alavancas | 64–72 | 9–12 |
| Mesmo gestor sem alavancas | 5–10 | 79–102 |

O critério "nunca abaixo de 50" é teste automatizado (`YearOne_CompetentManagerWithLevers_KeepsClientsSatisfied`). A diferença não veio de uma alavanca só: o gestor pega empréstimo quando a carga passa de 80%, contrata quando a receita já paga a folha nova (só 1 mês de reserva) e fecha vendas acima de 100%.

**Limitações e o que ficou de fora:**
- O gestor do harness nunca usou o freelancer, porque com as outras alavancas nenhuma NT ficou em risco. O freelancer só é coberto pelos testes unitários e pelo play-test.
- O contrato do estágio é fixo em 365 dias, e não de 6 a 12 meses como na proposta.
- Projetos de implantação/consultoria antes do MVP e metas do 1º ano (itens 5 e 6 da seção 3) não entraram na Fase A.
- O harness mede satisfação média, não diversão. Falta jogar de verdade para saber se as alavancas aparecem na hora certa.

## 8. Fase B: resultado (2026-12-20)

**Implementado (save v6, migração v5→v6):** projetos internos de operação no painel Investir, que agora tem três frentes (Operação, Comercial, Pessoas). Cada projeto custa caixa na hora, vira tarefa no Backlog e vale para sempre depois de pronto. Fica fora de `Product.Features` de propósito: lá, cada item aumenta o esforço das Notas Técnicas, e ferramenta interna não muda o produto que o fisco regula.

| Projeto | Custo | Esforço | Mensal | Exige | Efeito |
|---|---|---|---|---|---|
| Base de conhecimento | R$ 6.000 | 1.200 | — | — | −20% chamados |
| Testes automatizados | R$ 5.000 | 1.800 | — | — | −25% bugs |
| Acompanhamento fiscal | R$ 2.000 | 300 | R$ 1.200 | — | +20 dias de prazo em cada NT nova |
| Monitoramento | R$ 8.000 | 1.000 | R$ 600 | Sala comercial | −50% quedas de infra e −50% no dano de cada queda |
| Portal do cliente | R$ 15.000 | 2.500 | R$ 300 | Sala comercial, base de conhecimento | −15% chamados (sobre o que sobrou), +0,1 satisfação/dia |
| Entrega contínua (CI/CD) | R$ 10.000 | 1.500 | R$ 400 | Sala comercial, testes automatizados | features e NTs 15% mais rápidas, +1 reputação por lançamento |

Fatores se combinam por produto (base + portal = 0,80 × 0,85 = −32% de chamados). O medidor de carga (Fase A) já usa os efeitos.

**Transparência (seção 4.5):**
- Cada card mostra "hoje pouparia ≈ N pontos/semana (X% da capacidade)", calculado como a diferença na demanda semanal com a carteira atual. A estimativa cresce com a carteira.
- O relatório "Retorno realizado" (este mês, mês passado, desde o início) soma chamados, bugs e quedas evitados, pontos poupados e dias de NT ganhos.
- Os números são **esperados**, não contados: a cada dia soma-se a diferença de probabilidade. O que deixou de acontecer não é observável, e contar assim não muda os sorteios da simulação (o determinismo por seed se mantém).

**Harness (gestor compra um projeto por vez a partir de 15 clientes, o de maior estimativa por ponto de esforço, com reserva de caixa):**

| Medida | Resultado |
|---|---|
| 1º ano, pior satisfação (5 seeds) | 63–71 (Fase A: 64–72); quase não sobra caixa para projetos no 1º ano |
| 3 anos | os 6 projetos concluídos em todas as seeds |
| Chamados evitados em 3 anos | 1.573–2.351 |
| Pontos poupados em 3 anos | 136 mil–199 mil (≈ 0,6–0,8 pessoa com habilidade 100, na média do período) |
| Quedas evitadas | 0: o gestor migra a infraestrutura antes de estourar a capacidade |

**Limitações e achados:**
- **Monitoramento só vale para quem atrasa a migração de infraestrutura.** Com o gestor do harness, não evitou nada. É coerente (monitorar não substitui capacidade), mas o card mostra "hoje não pouparia pontos" enquanto a infra estiver dentro da capacidade, e a decisão fica clara para o jogador.
- Acompanhamento fiscal não poupa pontos; dá prazo. A estimativa em pontos não o valoriza, então o gestor do harness o compra quando não há outro disponível.
- O acúmulo de caixa no fim do 3º ano continua (R$ 1,9–3,1 milhões). Os projetos são baratos perto disso; o problema é de sumidouro de dinheiro e fica para as fases C–E.
- O "avisa antes" do monitoramento (alerta de incidente) não entrou: só os fatores numéricos.

## 9. Fase C: resultado (2026-12-20)

**Implementado (save v7, migração v6→v7):** a frente Comercial do painel Investir. Cada dia tem interessados por canal; cada interessado tem um segmento e um plano desejado, e vira cliente se houver um plano à venda que ele aceite. A campanha única da v4 saiu.

**Segmentos**

| Segmento | Peso no mercado | Mensalidade | Chamados | Quer Básico / Pro / Empresarial |
|---|---|---|---|---|
| Varejo | 40% | ×0,90 | ×1,0 | 55 / 40 / 5% |
| Serviços | 25% | ×0,90 | ×0,8 | 40 / 45 / 15% |
| Indústria | 15% | ×1,50 | ×1,3 | 10 / 50 / 40% |
| Transporte | 8% | ×1,20 | ×1,1 | 20 / 50 / 30% |
| Escritórios contábeis | 12% | ×1,10 | ×1,2 | 15 / 50 / 35%; na indicação, cada um vale 5 clientes |

**Planos** (o jogador escolhe quais vender; pelo menos um)

| Plano | Mensalidade | Chamados | Atraso no suporte pesa | Observação |
|---|---|---|---|---|
| Básico | ×0,60 | ×0,6 | ×0,7 | não aceita módulos |
| Pro | ×1,10 | ×1,0 | ×1,0 | — |
| Empresarial | ×1,90 | ×1,7 | ×1,6 | exige reputação 30 para começar a vender |

Quem não encontra o plano que queria leva o melhor abaixo dele. Se só houver mais caros, aceita com 35% de chance por degrau. Tirar o Básico, portanto, traz menos clientes que pagam mais.

**Canais**

| Canal | Custo | Interessados | Regra |
|---|---|---|---|
| Orgânico | — | 0,15 + 0,009 × reputação por dia | mistura do mercado |
| Indicação | — | até 0,3/dia (satura) | só clientes com satisfação ≥ 75 |
| Anúncios | R$ 1, 3, 8 ou 20 mil/mês | 2,1 / 5,6 / 11,4 / 16,5 por mês | rendimento decrescente: R$ 473 a R$ 1.210 por interessado |
| Contadores | R$ 4 mil/mês | 0,22/dia | parceria que pode ser encerrada |
| Feiras | R$ 12, 20 e 35 mil | 0,9 / 1,0 / 1,3 por dia, por 30 dias | 16/03, 15/06 e 14/09; inscrição até 7 dias antes; +1, +2 e +3 de reputação |
| Integração com ERPs | R$ 20 mil + R$ 1.500/mês | 0,15/dia | projeto de 2.000 pontos; exige Escritório |
| Linhas de produto | — | 0,03 a 0,18/dia por linha | traz só os segmentos que a linha atende |
| Fundador em vendas | tempo dele | 0,3/dia | já existia (Fase A) |

- Anúncios e parceria são lançados por dia de uso e pagos no fechamento. Desligar na véspera não escapa da conta.
- O painel mostra, por canal: ritmo atual, clientes trazidos, gasto, CAC, receita e em quantos meses se paga. "Se paga" compara o CAC com a mensalidade sem imposto e **não desconta o custo de atender**.
- Módulos: o segmento que a linha atende contrata com o dobro da chance; os outros, com 0,4×.

**Harness, 40 seeds, 3 anos** (relatório sob demanda `ManySeeds_Managed_Report`)

| Medida | Fase B | Fase C |
|---|---|---|
| Falências | 2 | 0 |
| Satisfação média abaixo de 50 em algum dia do 1º ano | 6 | 3 |
| Caixa final mediano | R$ 3,13 milhões | R$ 3,07 milhões |

A comparação não é só da economia: o gestor automático também mudou. Ele demitia comparando o caixa com o custo bruto e afundava empresas perto do equilíbrio; agora compara com o prejuízo do mês. Parte da melhora nas falências pode vir daí.

**1º ano nas 5 seeds do teste:** com as alavancas, pior satisfação média de 70 a 74 e 4 a 16 cancelamentos; sem elas, 5 a 12 e 45 a 91 cancelamentos.

**Uso dos canais (3 anos, 5 seeds):** todos foram usados. CAC realizado: ERPs R$ 594–746, contadores R$ 511–643, feiras R$ 588–746, anúncios R$ 1.036–1.216. No 1º ano o gestor quase não usa canal pago: o caixa vai para equipe e infraestrutura, e a carteira cresce por orgânico e indicação.

**Calibração:** a primeira versão dobrava a carteira do 2º ano e terminava com R$ 9,8 a 10,5 milhões, porque os canais novos somavam por cima do orgânico, que já embutia parte da indicação. O orgânico caiu de 0,012 para 0,009 por ponto de reputação e o bônus das linhas caiu 40%. O teto de chamados por dia subiu de 20 para 100, para não esconder a demanda de carteiras grandes.

**Limitações e o que ficou de fora:**
- Cliente antigo mantém plano e mensalidade: não há mudança de plano nem reajuste.
- Ligar e desligar planos é grátis e imediato.
- Equipe de vendas dependia de papéis de funcionário; entrou na Fase D (seção 10).
- O caixa continua acumulando no 3º ano, no mesmo nível da Fase B. Marketing não é o sumidouro que faltava.
- Pesos e preços são suposições de jogo, não dados de mercado.

## 10. Fase D: resultado (2026-12-20)

**Implementado (save v8, migração v7→v8):** papéis, moral, benefícios, reajuste salarial, pedidos de demissão e equipe de vendas. A troca de papel fica no painel Equipe; o resto, em Investir → Pessoas.

**Papéis** (rendimento por tipo de trabalho)

| Papel | Desenvolvimento | Suporte | Operação | Salário | Candidatos |
|---|---|---|---|---|---|
| Dev | ×1,0 | ×1,0 | ×1,0 | ×1,00 | 45% |
| Suporte | ×0,5 | ×1,6 | ×0,5 | ×0,75 | 30% |
| Vendas | não pega tarefas | — | — | ×0,90 | 15% |
| DevOps | ×0,8 | ×0,8 | ×1,6 | ×1,15 | 10% |

- Vendas traz até 0,5 interessado por dia com habilidade 100; a equipe inteira satura em 1,0. A folha dos vendedores entra como gasto do canal, então o CAC deles é comparável ao dos outros.
- DevOps aumenta a capacidade da infraestrutura em até 40% com habilidade 100, com teto de 50% somando todos.
- Trocar de papel recomeça a integração (40% de rendimento, 20 dias) e não muda o salário.

**Moral** (0 a 100; anda 1 ponto por dia até o alvo)

| Componente | Efeito no alvo |
|---|---|
| Base | 60 |
| Salário diante do mercado | −30 a +10 |
| Benefícios | até +24 |
| Sobrecarga (carga da equipe acima de 100%) | até −25 |

- Rendimento de 80% (moral 0) a 110% (moral 100). Abaixo de 40 a pessoa pode pedir demissão, com até 80% de chance por mês em 0.
- Cada pedido de demissão custa 2 de reputação e tira 4 de moral de quem ficou.
- **Clima:** com 3 contratados ou mais, moral média de 75 para cima dá +2 de reputação na virada do mês; abaixo de 60, tira 2.
- Treinar ou ganhar habilidade sobe o salário de mercado. Quem não recebe reajuste perde moral.

| Benefício | Custo por pessoa/mês | Moral | Extra |
|---|---|---|---|
| Home office | R$ 120 | +5 | cansa 10% menos |
| Vale-refeição | R$ 450 | +9 | — |
| Plano de saúde | R$ 350 | +10 | — |

Benefícios são cobrados por dia de uso, no fechamento. Cortar um tira 12 de moral de cada contratado.

**Harness, 40 seeds, 3 anos** (`ManySeeds_Managed_Report`, com o mesmo gestor nos dois casos)

| Medida | Cuida da equipe | Ignora salários e benefícios |
|---|---|---|
| Falências | 0 | 0 |
| Satisfação média abaixo de 50 em algum dia do 1º ano | 2 | 2 |
| Pedidos de demissão por partida | 0,0 | 4,0 |
| Caixa final mediano | R$ 3,73 milhões | R$ 3,40 milhões |

Comparando seed a seed, cuidar termina com mais caixa em 24 de 40, com diferença mediana de R$ 282 mil.

**Calibração:** na primeira versão, ignorar a equipe era mais lucrativo (R$ 3,69 contra R$ 3,23 milhões), mesmo com 3,7 demissões por partida. A causa é que o ganho de rendimento não pagava reajustes e benefícios. O clima na reputação, o abalo dos colegas e benefícios mais baratos inverteram o resultado.

**Limitações e o que ficou de fora:**
- A vantagem de cuidar é pequena, e os parâmetros foram ajustados e medidos nas mesmas 40 seeds. É um indício, não uma prova.
- Na seed 26, cuidar foi pior: satisfação mínima de 24 no 1º ano (45 ignorando) e R$ 0,42 milhão no fim (R$ 1,45 milhão ignorando).
- Quem oferece os três benefícios e corrige salários nunca vê um pedido de demissão. Falta pressão para o jogador cuidadoso.
- O gestor terminou com DevOps em 1 de 40 partidas. O papel é coberto só por testes unitários, e o valor dele não está medido.
- O gestor também mudou nesta fase: contrata por papel e muda de escritório com 1 mês de reserva quando a receita cobre os custos novos. Os números não são comparáveis um a um com a Fase C.
- O caixa continua acumulando no 3º ano, agora acima da Fase C. Benefícios e salários também não são o sumidouro que faltava.
- Trilhas de treinamento (seção 4.3) não entraram.
- Valores de salário, benefício e moral são suposições de jogo, não dados de mercado.

## 11. Fase E: resultado (2026-12-20)

**Implementado (save v9, migração v8→v9):** investidor opcional, metas trimestrais com pressão, perda do comando como segundo fim de jogo, recompra e metas por fase. Tudo no painel novo **Metas**.

**Rodadas** (cada uma vale uma vez por partida)

| Rodada | Fatia | Dinheiro | Exige | Crescimento cobrado por trimestre |
|---|---|---|---|---|
| Investidor anjo | 15% | 12 meses de receita, de R$ 50 mil a R$ 150 mil | 8 clientes | até 40% |
| Seed | 20% | 10 meses de receita, de R$ 300 mil a R$ 1,5 milhão | 100 clientes, R$ 40 mil/mês, reputação 50 | até 50% |

- **Crescimento:** o cobrado cai com o tamanho, `máximo × 300 mil ÷ (300 mil + receita)`, com piso de 3%. Também é preciso satisfação média de 60.
- **Lucro:** a cada fechamento com lucro, o investidor leva a fatia dele. Prejuízo não gera cobrança.
- **Prazo:** trimestre civil. A primeira meta tem pelo menos 80 dias.
- **Pressão:** 1 falha = aviso; 2 seguidas = exigência; 3 = o fundador perde o comando e o jogo acaba.
- **Resposta à exigência**, em até 30 dias:
  - plano de cortes: sem contratar nem anunciar até o fim do trimestre, e a meta vira não ter prejuízo. Cumprir baixa a pressão um degrau;
  - meta cheia: sem restrições. Cumprir zera a pressão. É o que vale se ninguém responder.
- **Recompra:** fatia × 12 meses de receita, no mínimo 150% do investido.

**Metas por fase:** 3 ou 4 por nível de escritório. Cada meta dá +1 de reputação, e a fase completa dá mais +1. Meta cumprida não se perde. Em saves antigos, o que já foi alcançado é reconhecido no dia seguinte, com a reputação correspondente.

**Harness, 40 seeds, 3 anos** (`ManySeeds_Managed_Report`)

| Gestor | Metas cumpridas | Metas falhas | Exigências respondidas | Perdas de comando | Caixa final mediano |
|---|---|---|---|---|---|
| Cuida da equipe, sem investidor | — | — | — | — | R$ 4,44 milhões |
| Cuida da equipe, com investidor | 375 | 1 | 0 | 0 | R$ 3,04 milhões |
| Ignora a equipe, com investidor | 298 | 7 | 3 | 0 | R$ 4,11 milhões |
| Ignora a equipe e as alavancas, com investidor | 198 | 122 | 74 | 0 | R$ 0,84 milhão |

Nenhuma partida faliu em nenhum dos casos.

**Calibração:** na primeira versão a cobrança (15% e 20%) era irrelevante, porque o crescimento real no pior decil ia de 20% a 70% por trimestre. O plano de cortes zerava a pressão; agora só baixa um degrau.

**Limitações:**
- Para quem joga bem, a pressão quase não aparece: 1 falha em 376 metas. Ela pesa em quem joga mal.
- O gestor automático nunca perdeu o comando, porque sempre responde à exigência. A perda foi verificada por teste unitário e no play test, com a meta forçada, não numa partida natural.
- O dinheiro do investidor não deu vantagem mensurável ao gestor que joga bem: ele termina com R$ 1,4 milhão a menos, somando a parte do lucro e a recompra. O gestor também não usa o dinheiro para acelerar de propósito.
- As metas por fase deixaram a economia mais generosa: sem investidor, o caixa mediano passou de R$ 3,73 para R$ 4,44 milhões. O acúmulo no 3º ano piorou.
- Parâmetros ajustados e medidos nas mesmas 40 seeds. Percentuais, múltiplos e valores são suposições de jogo, não dados de mercado.
