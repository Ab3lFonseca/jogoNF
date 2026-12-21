# GDD — Tycoon de Tecnologia Fiscal (título provisório)

> Versão 0.1 · Fase 0 (pré-produção) · Documento vivo: toda decisão nova entra aqui ou em `Decisoes.md`.

## 1. Pitch

Você funda, sozinho, uma software house que desenvolve um emissor de NF-e. Programa as primeiras
versões, conquista os primeiros clientes e cresce até virar uma grande empresa de tecnologia fiscal,
com departamentos de Projetos, Desenvolvimento, Financeiro, Comercial e Suporte. Tudo isso enquanto o
fisco muda as regras no meio do caminho.

## 2. Decisões fechadas

| Tema | Decisão |
|---|---|
| Engine | Unity 6 LTS, C#, URP |
| Plataforma | PC (Windows 64 bits), distribuição Steam + build portátil e instalador |
| Papel do jogador | Visão de deus (câmera de gestão). O **fundador** é um funcionário especial controlado indiretamente |
| Câmera | Perspectiva orbital: zoom, rotação em passos, inclinação limitada. Modo "seguir funcionário" opcional |
| Idiomas | pt-BR e inglês no lançamento. Nenhum texto fixo no código |
| Realismo fiscal | **Alto no conteúdo** (documentos, rejeições, contingência, Notas Técnicas, Reforma Tributária), **abstrato na operação** (nada de burocracia repetitiva) |
| Equipe / orçamento | Solo + Claude. Só assets gratuitos com licença verificada (CC0 ou equivalente) |
| Arte | 3D estilizado low-poly, paleta em atlas, paredes em cutaway |

Pendente: modelo comercial (sugestão: premium).

## 3. Pilares de design

1. **O fisco é o vilão imprevisível.** Mudanças regulatórias com prazo amarram todos os departamentos.
2. **Crescer dói.** Cada salto de escala (garagem → sala → andar → prédio) cria problemas novos de gente, processo e infraestrutura.
3. **Gente não é recurso genérico.** Funcionários têm habilidades, personalidade, moral e carreira.
4. **Leitura imediata.** Qualquer problema é visível no escritório antes de aparecer num gráfico.

## 4. Loop principal

```
Contratos/clientes ──► backlog (features, bugs, obrigações fiscais)
        ▲                         │
        │                         ▼
  reputação/receita ◄── entrega ◄── equipe trabalha (tempo, habilidade, moral)
        │                         │
        └── chamados/incidentes ◄─┘ (qualidade baixa, atraso, infra fraca)
```

**Loop de médio prazo:** reinvestir caixa em contratação, espaço, equipamentos e pesquisa (árvore de progressão).
**Loop de longo prazo:** ampliar o portfólio de documentos fiscais e de mercados até o endgame (liderança de mercado ou IPO).

## 5. Mecânica central: Nota Técnica

1. Um evento regulatório publica uma mudança (ex.: novo campo obrigatório, nova regra de validação) com **data de vigência**.
2. Isso gera um **épico obrigatório** no backlog, com esforço estimado por área (backend, banco, testes).
3. O jogador, ou o gerente de projetos, prioriza contra features comerciais.
4. **Na vigência:**
   - Cliente com versão atualizada: emite normalmente.
   - Cliente sem a versão: **rejeições**, que viram pico de chamados, queda de reputação e risco de churn (e multa contratual de SLA, se houver).
5. Entrega antecipada dá bônus de reputação e chance de captar clientes de concorrentes atrasados.

**Implementado no núcleo (2026-12-20):**
- A primeira NT sai 60 a 120 dias depois do lançamento; as seguintes, a cada 90 a 150 dias.
- A vigência fica 45 a 75 dias depois da publicação.
- O esforço vai de 600 a 1600 pontos, com +12% por feature já lançada.
- A tarefa fiscal tem prioridade 3 (bug 2, feature 1). O jogador pode mudar a prioridade com `SetTaskPriorityCommand`.
- Entrega com 15 dias ou mais de antecedência: +3 de reputação. No prazo: +1.
- Vigência sem entrega: −3 de reputação, −1 por semana de atraso e −4 de satisfação por dia em todos os clientes enquanto durar.
- A captação de clientes de concorrentes ainda não existe. Os chamados de suporte entraram depois (ver abaixo).

**Backlog contínuo e churn (2026-12-20):**
- Depois do lançamento surgem bugs diários (3% + 1% por cliente, teto de 60%).
- Com 3 clientes ou mais, surgem pedidos mensais: features reais da NF-e (CC-e, inutilização, envio de XML,
  importação de XML, manifestação do destinatário, relatórios, contingência EPEC) e, depois que acabam, melhorias genéricas.
- A satisfação de cada cliente (0–100) recupera 0,5 por dia, cai 0,35 por bug aberto (teto de 2/dia) e
  sobe 8 quando um pedido de cliente é entregue.
- No fechamento do mês, a chance de churn é 1% mais até 35% abaixo de 50 de satisfação.
- A perda de reputação por churn tem teto de 3 por mês.

**Equipe, escritório, suporte e impostos (2026-12-20, save v3):**
- **Contratação:** 4 candidatos (3 até o save v7) renovados toda segunda-feira (habilidade 20–85), que expiram em 7 dias.
  O salário pedido é R$ 2.000 + R$ 60 por ponto de habilidade, vezes o fator do papel (save v8), ±10%. Contratar custa R$ 1.000.
  O contratado começa rendendo 40% e chega a 100% em 20 dias.
- **Demissão:** rescisão de 1,5 salário, e as tarefas em andamento voltam à fila. O fundador não pode ser demitido.
- **Folha:** salário + 35% de encargos (exceto fundador) + R$ 400 de estrutura por pessoa.
- **Escritório:**

  | Nível | Lugares | Aluguel/mês | Mudança |
  |---|---|---|---|
  | Garagem | 2 | R$ 500 | — |
  | Sala comercial | 6 | R$ 2.500 | R$ 8.000 |
  | Escritório | 20 | R$ 9.000 | R$ 40.000 |
  | Andar corporativo | 60 | R$ 30.000 | R$ 150.000 |
  | Prédio próprio | 200 | R$ 90.000 | R$ 600.000 |

- **Suporte:** cada cliente tem 2% de chance diária de abrir um chamado, +25% enquanto houver NT vencida
  (teto de 20 por dia). O SLA é de 3 dias. Chamado fora do SLA tira 1,5 de satisfação por dia daquele cliente;
  resolvido dentro do SLA, dá +1.
- **Impostos:** 6% sobre a receita no fechamento (Simples Nacional, Anexo III, 1ª faixa, simplificado).
- **Indicação:** satisfação média ≥ 70 no início do mês dá +1 de reputação. A captação diária escala com a reputação.

**Alavancas do 1º ano (2026-12-20, save v5):** o vale entre ~27 clientes (o fundador sozinho satura) e ~45 (a primeira contratação se paga) continua existindo, mas o jogador o vê chegar e tem como atravessá-lo. Valores e resultado do harness em `Plano-Inicio-e-Investimentos.md`, seção 7.

**Projetos de operação (2026-12-20, save v6):** o painel Investir tem três frentes: Operação, Comercial e Pessoas. Em Operação, além da infraestrutura, há seis projetos internos (base de conhecimento, testes automatizados, acompanhamento fiscal, monitoramento, portal do cliente e CI/CD). Eles custam caixa e pontos da equipe e reduzem para sempre o custo de servir cada cliente. É a escolha entre "crescer" (marketing, linhas) e "aguentar crescer". Cada card mostra quanto pouparia hoje, e o relatório mostra o retorno realizado. Valores em `Plano-Inicio-e-Investimentos.md`, seção 8.
- **Carga:** demanda semanal estimada ÷ capacidade da equipe, na barra superior; o painel Clientes diz até quantos clientes a equipe atual aguenta.
- **Foco do fundador:** Desenvolvimento, Suporte (chamados primeiro, 1,5×) ou Vendas (+0,3 cliente/dia, não programa).
- **Limite de vendas:** clientes além do limite mensal vão para uma fila de espera; metade desiste a cada mês e as desistências custam reputação.
- **Estagiário:** barato, sem encargos nem rescisão, rende metade, cresce 2 pontos por mês e sai após 1 ano.
- **Freelancer:** paga-se à vista para tirar uma tarefa do Backlog (exceto o MVP), com prazo de entrega; até 3 ao mesmo tempo.
- **Empréstimo:** capital de giro com limite atrelado à receita, 2,5% ao mês, 12 parcelas no fechamento.

**Comercial (2026-12-20, save v7):** cada interessado chega por um canal, pertence a um de 5 segmentos (varejo, serviços, indústria, transporte, escritórios contábeis) e quer um de 3 planos (Básico, Pro, Empresarial). O jogador decide quais planos vender, quanto gastar em anúncios, se mantém a parceria com contadores e em quais feiras do ano se inscreve; também pode abrir o canal de ERPs com um projeto da equipe. O painel mostra por canal o custo por cliente (CAC), a receita e em quantos meses ele se paga. Valores em `Plano-Inicio-e-Investimentos.md`, seção 9.

**Pessoas (2026-12-20, save v8):** cada contratado tem um papel (Dev, Suporte, Vendas ou DevOps), que define o que ele faz bem, quanto custa e o que pega do Backlog. Vendedores não pegam tarefas: trazem clientes. Cada um também tem moral, puxada pelo salário diante do mercado, pelos benefícios e pela sobrecarga. Moral baixa reduz o rendimento e leva a pedidos de demissão; o clima da equipe mexe na reputação todo mês. O jogador responde com reajustes, benefícios (home office, vale-refeição, plano de saúde), contratação e troca de papel. Valores em `Plano-Inicio-e-Investimentos.md`, seção 10.

**Investidor e metas (2026-12-20, save v9):** cada nível de escritório tem 3 ou 4 metas visíveis que dão reputação e não bloqueiam nada. O investidor é opcional: põe dinheiro na empresa em troca de uma fatia, leva essa parte do lucro e cobra crescimento e satisfação a cada trimestre. Falhas seguidas escalam de aviso para exigência (cortar gastos ou manter a meta) e, na terceira, o fundador perde o comando. O jogador pode recomprar a fatia. Valores em `Plano-Inicio-e-Investimentos.md`, seção 11.

**Produtos e investimentos (2026-12-20, save v4):**
- **Linhas de produto.** Cada linha é outro documento fiscal. Desenvolver custa caixa na hora e vira tarefa no Backlog. Depois de lançada, a linha traz interessados dos segmentos que atende, e os clientes contratam o módulo, que soma na mensalidade: 25% já assinam com ele, e quem tem satisfação ≥ 60 adota aos poucos (chance ×2 no segmento atendido, ×0,4 nos outros; o plano Básico não aceita módulos).

  | Linha | Exige | Custo | Esforço | Módulo/mês | Interessados/dia |
  |---|---|---|---|---|---|
  | NFC-e | Sala comercial | R$ 10.000 | 2.000 | +R$ 90 | +0,06 |
  | NFS-e Nacional | Sala comercial | R$ 12.000 | 2.200 | +R$ 80 | +0,09 |
  | CT-e | Escritório | R$ 30.000 | 3.500 | +R$ 150 | +0,12 |
  | MDF-e | Escritório + CT-e | R$ 15.000 | 1.500 | +R$ 70 | +0,03 |
  | SPED / EFD ICMS-IPI | Andar corporativo | R$ 60.000 | 6.000 | +R$ 200 | +0,15 |
  | Apuração IBS/CBS | Andar corporativo | R$ 80.000 | 7.000 | +R$ 180 | +0,18 |
- **Marketing.** Substituído pelos canais da frente Comercial (save v7, acima).
- **Treinamento.** R$ 3 mil por curso dá +6 de habilidade. Cada pessoa pode fazer um curso a cada 60 dias.
- **Infraestrutura.** Quatro níveis:

  | Nível | Capacidade | Custo mensal | Migração |
  |---|---|---|---|
  | VPS | 60 clientes | R$ 300/mês | — |
  | Nuvem gerenciada | 250 clientes | R$ 1.500/mês | R$ 5 mil |
  | Cluster | 1.000 clientes | R$ 6.000/mês | R$ 25 mil |
  | Multirregião | 5.000 clientes | R$ 20.000/mês | R$ 90 mil |

  Acima da capacidade, há chance diária de queda: a satisfação de todos cai 3 pontos e um incidente entra no Backlog como bug.

**Camada jogável (2026-12-20):**
- Escritório 3D por nível, com mesas iguais à capacidade.
- Funcionários que chegam, sentam para trabalhar, tomam café quando cansados e vão embora.
- Quadro branco com a próxima NT.
- HUD com:
  - barra de indicadores;
  - alerta fiscal;
  - painéis de Backlog (prioridades), Equipe (contratar e demitir), Escritório (mudar), Produtos (linhas), Investir (infraestrutura, marketing, treinamento), Clientes, Fisco, Finanças e Metas;
  - notificações.
- Menus principal, de pausa e de fim de jogo (falência ou perda do comando).
- Velocidades: pausa, 1× (1 hora de jogo por segundo), 2× e 4×.

Outros eventos: instabilidade da SEFAZ (força contingência), certificado A1 de cliente vencendo, pico de
NFC-e na Black Friday, auditoria de cliente, ataque de segurança, saída de um sênior-chave.

## 6. Sistemas (escopo total)

Funcionários · Contratação/demissão · Carreira · Departamentos · Projetos e tarefas · Desenvolvimento
de produtos · Clientes · Contratos · Suporte (N1–N3, SLA) · Incidentes · Financeiro (caixa, folha,
impostos, empréstimos, investimento, falência) · Reputação · Pesquisa/progressão · Construção e
mobiliário · Eventos · Save/load · Dificuldade.

## 7. Progressão (resumo)

| Tier | Espaço | Equipe | Desbloqueios-chave | Gate de saída |
|---|---|---|---|---|
| 0 | Garagem | Fundador | NF-e básica, servidor caseiro | 3 clientes + caixa mínimo |
| 1 | Sala | 1–5 | Cancelamento, CC-e, contingência, 1ª contratação, canal de contadores | Reputação N, 10 clientes |
| 2 | Escritório | 6–20 | Gerente de projetos, NFC-e, API para ERPs, Suporte N1, cloud | MRR alvo, processo de deploy |
| 3 | Andar | 20–60 | CT-e, MDF-e, NFS-e nacional, N2/N3, comercial, RH, compliance | Reputação alta, uptime alvo |
| 4 | Prédio | 60+ | SPED/EFD, IBS/CBS, investimento, M&A | Endgame |

Detalhamento por nó: `Progressao.md` (a escrever na Fase 1).

## 8. Escopo da Fase 0 (agora)

- GDD (este documento) e arquitetura (`Arquitetura.md`).
- Projeto Unity criado com estrutura de pastas e assembly definitions.
- **Spike do núcleo de simulação:** relógio, caixa, um funcionário (o fundador), uma tarefa de desenvolvimento, um cliente pagando mensalidade, save/load versionado, com testes.
- **Pipeline de build Windows:** script, versionamento, validação, smoke test do executável e esqueleto do instalador Inno Setup.
- **Stress test técnico:** 300 agentes navegando num escritório de teste, com meta de FPS a definir no hardware-alvo.

**Critério de saída da Fase 0:** os testes do núcleo passam, a build Windows é gerada por script, o smoke
test do executável passa fora do editor e o resultado do stress test fica documentado.

**Estado (2026-12-20): critérios atendidos em Development (Mono).** 30/30 testes no .NET e no EditMode.
Build e instalador gerados por script. Smoke test aprovado no executável e no jogo instalado. Stress test
documentado em `StressTest.md`. Migração para URP feita em seguida, com o stress test refeito (300 agentes:
393 FPS médios, 1% low 198). Ficam para a Fase 1: build Release (IL2CPP), job da Unity no CI e meta de FPS
no hardware-alvo.
