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

1. **Investidor com participação:** entra (muda o tom, com metas e pressão) ou fica só empréstimo?
2. **Papéis de funcionário** (dev, suporte, vendas, devops): entram? Recomendo que sim. É o padrão do gênero e torna o suporte uma escolha de contratação.
3. **Segmentos de cliente:** entram? Recomendo que sim, porque é o que dá sentido conjunto a produtos e marketing.
4. **Preço ajustável pelo jogador:** entra? Recomendo que sim, com 3 planos fixos em vez de preço livre, por ser mais fácil de balancear.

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
