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
- A captação de clientes de concorrentes e os chamados de suporte ainda não existem.

**Backlog contínuo e churn (2026-12-20):**
- Depois do lançamento surgem bugs diários (3% + 1% por cliente, teto de 60%).
- Com 3 clientes ou mais, surgem pedidos mensais: features reais da NF-e (CC-e, inutilização, envio de XML,
  importação de XML, manifestação do destinatário, relatórios, contingência EPEC) e, depois que acabam, melhorias genéricas.
- A satisfação de cada cliente (0–100) recupera 0,5 por dia, cai 0,35 por bug aberto (teto de 2/dia) e
  sobe 8 quando um pedido de cliente é entregue.
- No fechamento do mês, a chance de churn é 1% mais até 35% abaixo de 50 de satisfação.
- A perda de reputação por churn tem teto de 3 por mês.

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
