using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Core;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Bootstrap.Presentation
{
    /// <summary>Painéis laterais da HUD.</summary>
    public enum HudPanel
    {
        None,
        Backlog,
        Team,
        Office,
        Clients,
        Fiscal,
        Finance,
        Products,
        Investments,
        Goals,
    }

    /// <summary>
    /// HUD e menus em UI Toolkit, montados em código (sem UXML: tudo é dinâmico).
    /// Cada painel tem uma "chave de estrutura": se ela muda, o painel é reconstruído; se não,
    /// só os valores (barras e textos) são atualizados no lugar, para não destruir botões
    /// sob o cursor no meio de um clique.
    /// </summary>
    public sealed class GameHud
    {
        private const float TickInterval = 0.25f;
        private const float ToastLifetime = 6f;
        private const int MaxToasts = 5;
        private const int MaxRows = 60;
        /// <summary>Primeiro valor ao ligar o limite de vendas com "+".</summary>
        private const int SignupLimitStart = 5;

        private readonly GameController _ctl;
        private readonly VisualElement _root;
        private readonly VisualElement _hud;
        private readonly Label _company;
        private readonly Label _date;
        private readonly Label _cash;
        private readonly Label _mrr;
        private readonly Label _reputation;
        private readonly Label _clients;
        private readonly Label _satisfaction;
        private readonly Label _staff;
        private readonly Label _load;
        private readonly Button[] _speedButtons = new Button[4];
        private readonly VisualElement _alertBar;
        private readonly Label _alertText;
        private HudPanel _alertPanel = HudPanel.Fiscal;
        /// <summary>Ação de investidor à espera do segundo clique (id da rodada ou "recompra").</summary>
        private string _pendingInvestor;
        private readonly Dictionary<HudPanel, Button> _navButtons = new Dictionary<HudPanel, Button>();
        private readonly VisualElement _panel;
        private readonly Label _panelTitle;
        private readonly Label _panelSubtitle;
        private readonly ScrollView _panelScroll;
        private readonly VisualElement _toasts;
        private readonly VisualElement _selectionCard;
        private readonly Label _selectionTitle;
        private readonly Label _selectionBody;
        private readonly VisualElement _overlayHost;

        private readonly List<Action> _refreshers = new List<Action>();
        private readonly List<(VisualElement element, float expires, string group, int count, string baseText)> _toastItems =
            new List<(VisualElement, float, string, int, string)>();

        private HudPanel _openPanel = HudPanel.None;
        private string _panelKey;
        private float _nextTick;
        private int _generation;
        private InvestFront _investFront = InvestFront.Operations;
        private int _pendingFireId;
        /// <summary>Contratado com a escolha de papel aberta no painel Equipe; 0 = nenhum.</summary>
        private int _roleEditId;
        private float _pendingFireUntil;
        private EmployeeAvatar _selected;

        public HudPanel OpenPanel => _openPanel;
        public bool IsOverlayOpen => _overlayHost.childCount > 0;

        public GameHud(GameController controller, VisualElement documentRoot)
        {
            _ctl = controller ?? throw new ArgumentNullException(nameof(controller));
            documentRoot.pickingMode = PickingMode.Ignore;
            var sheet = Resources.Load<StyleSheet>("UI/Game");
            if (sheet == null) throw new InvalidOperationException("Folha de estilo ausente: Resources/UI/Game.uss");
            documentRoot.styleSheets.Add(sheet);

            _root = E("root");
            _root.pickingMode = PickingMode.Ignore;
            documentRoot.Add(_root);

            _hud = E("root");
            _hud.pickingMode = PickingMode.Ignore;
            _root.Add(_hud);

            // Barra superior
            var top = E("top-bar");
            _hud.Add(top);
            _company = L(string.Empty, "company");
            top.Add(_company);
            _date = Stat(top, "Data");
            _cash = Stat(top, "Caixa");
            _mrr = Stat(top, "Receita/mês");
            _reputation = Stat(top, "Reputação");
            _clients = Stat(top, "Clientes");
            _satisfaction = Stat(top, "Satisfação");
            _staff = Stat(top, "Equipe");
            _load = Stat(top, "Carga");
            var spacer = E("spacer");
            spacer.pickingMode = PickingMode.Ignore;
            top.Add(spacer);
            string[] speeds = { "Pausa", "1×", "2×", "4×" };
            for (int i = 0; i < speeds.Length; i++)
            {
                int index = i;
                _speedButtons[i] = B(speeds[i], () => _ctl.SetSpeed(index), "btn");
                top.Add(_speedButtons[i]);
            }
            top.Add(B("Menu", () => _ctl.TogglePauseMenu(), "btn"));

            // Alerta fiscal
            _alertBar = E("alert-bar", "hidden");
            _alertText = L(string.Empty, "alert-text");
            _alertBar.Add(_alertText);
            _alertBar.RegisterCallback<ClickEvent>(_ => { if (_openPanel != _alertPanel) Open(_alertPanel); });
            _hud.Add(_alertBar);

            // Corpo: navegação + painel
            var body = E("body");
            body.pickingMode = PickingMode.Ignore;
            _hud.Add(body);
            var nav = E("side-nav");
            nav.pickingMode = PickingMode.Ignore;
            body.Add(nav);
            AddNav(nav, HudPanel.Backlog, "Backlog");
            AddNav(nav, HudPanel.Team, "Equipe");
            AddNav(nav, HudPanel.Office, "Escritório");
            AddNav(nav, HudPanel.Products, "Produtos");
            AddNav(nav, HudPanel.Investments, "Investir");
            AddNav(nav, HudPanel.Clients, "Clientes");
            AddNav(nav, HudPanel.Fiscal, "Fisco");
            AddNav(nav, HudPanel.Finance, "Finanças");
            AddNav(nav, HudPanel.Goals, "Metas");

            _panel = E("side-panel", "hidden");
            body.Add(_panel);
            var header = E("row");
            header.style.borderBottomWidth = 0;
            _panelTitle = L(string.Empty, "panel-title", "row-main");
            header.Add(_panelTitle);
            header.Add(B("Fechar", () => Open(HudPanel.None), "btn", "small"));
            _panel.Add(header);
            _panelSubtitle = L(string.Empty, "panel-subtitle");
            _panel.Add(_panelSubtitle);
            _panelScroll = new ScrollView(ScrollViewMode.Vertical);
            _panelScroll.AddToClassList("scroll");
            _panel.Add(_panelScroll);

            _toasts = E("toasts");
            _toasts.pickingMode = PickingMode.Ignore;
            _hud.Add(_toasts);

            _selectionCard = E("selection-card", "hidden");
            _selectionTitle = L(string.Empty, "panel-title");
            _selectionBody = L(string.Empty, "row-detail");
            _selectionBody.style.fontSize = 14;
            _selectionCard.Add(_selectionTitle);
            _selectionCard.Add(_selectionBody);
            _hud.Add(_selectionCard);

            _overlayHost = new VisualElement();
            _overlayHost.pickingMode = PickingMode.Ignore;
            _overlayHost.style.position = Position.Absolute;
            _overlayHost.style.left = 0;
            _overlayHost.style.top = 0;
            _overlayHost.style.right = 0;
            _overlayHost.style.bottom = 0;
            _root.Add(_overlayHost);

            SetHudVisible(false);
        }

        // ---------- API usada pelo controlador ----------

        public void SetHudVisible(bool visible) => _hud.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Nova simulação ligada (novo jogo ou carregamento): invalida caches de painel.</summary>
        public void OnSimulationBound()
        {
            _generation++;
            _panelKey = null;
            _selected = null;
            _pendingFireId = 0;
            foreach (var t in _toastItems) t.element.RemoveFromHierarchy();
            _toastItems.Clear();
            Open(HudPanel.None);
        }

        /// <summary>
        /// Primeiro texto visível fora da fonte do projeto ou sem tamanho na tela; null se está tudo certo (play-test).
        /// </summary>
        public string FindFontProblem()
        {
            string problem = null;
            _root.Query<TextElement>().ForEach(t =>
            {
                if (problem != null || string.IsNullOrEmpty(t.text)) return;
                var font = t.resolvedStyle.unityFontDefinition.fontAsset;
                if (font == null || font.name != "InterRegular") problem = $"\"{t.text}\" usa {(font == null ? "fonte do sistema" : font.name)}";
                else if (t.MeasureTextSize(t.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x <= 0f)
                    problem = $"\"{t.text}\" não é desenhado";
            });
            return problem;
        }

        /// <summary>Abre o painel Equipe com a escolha de papel de uma pessoa (usado pelo play-test).</summary>
        public void OpenRolePicker(int employeeId)
        {
            _roleEditId = employeeId;
            _panelKey = null;
            if (_openPanel != HudPanel.Team) Open(HudPanel.Team);
        }

        public void Open(HudPanel panel)
        {
            if (panel != HudPanel.None && panel == _openPanel) panel = HudPanel.None;
            _openPanel = panel;
            _pendingInvestor = null;
            _panelKey = null;
            foreach (var kv in _navButtons) kv.Value.EnableInClassList("selected", kv.Key == panel);
            _panel.EnableInClassList("hidden", panel == HudPanel.None);
            _nextTick = 0f;
        }

        public void Select(EmployeeAvatar avatar)
        {
            _selected = avatar;
            _nextTick = 0f;
        }

        public bool IsPointerOverUi()
        {
            var panel = _root.panel;
            if (panel == null) return false;
            Vector2 screen = Input.mousePosition;
            screen.y = Screen.height - screen.y;
            var picked = panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, screen));
            return picked != null;
        }

        public void Toast(string text, string kind = null, string group = null)
        {
            float now = Time.unscaledTime;
            if (group != null && _toastItems.Count > 0)
            {
                var last = _toastItems[_toastItems.Count - 1];
                if (last.group == group && last.expires - now > ToastLifetime - 3f)
                {
                    int count = last.count + 1;
                    ((Label)last.element).text = $"{last.baseText} (×{count})";
                    _toastItems[_toastItems.Count - 1] = (last.element, now + ToastLifetime, group, count, last.baseText);
                    return;
                }
            }
            var label = L(text, "toast");
            if (!string.IsNullOrEmpty(kind)) label.AddToClassList(kind);
            _toasts.Add(label);
            _toastItems.Add((label, now + ToastLifetime, group, 1, text));
            while (_toastItems.Count > MaxToasts)
            {
                _toastItems[0].element.RemoveFromHierarchy();
                _toastItems.RemoveAt(0);
            }
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = _toastItems.Count - 1; i >= 0; i--)
            {
                if (_toastItems[i].expires > now) continue;
                _toastItems[i].element.RemoveFromHierarchy();
                _toastItems.RemoveAt(i);
            }

            if (now < _nextTick) return;
            _nextTick = now + TickInterval;
            var sim = _ctl.Simulation;
            if (sim == null) return;

            RefreshTopBar(sim);
            RefreshAlert(sim);
            RefreshSelection(sim);
            if (_pendingFireId != 0 && now > _pendingFireUntil) _pendingFireId = 0;
            RefreshPanel(sim);
        }

        // ---------- barra superior e alertas ----------

        private void RefreshTopBar(Simulation sim)
        {
            var s = sim.State;
            _company.text = s.CompanyName;
            _date.text = Texts.DateTime(sim.Now);
            _cash.text = Texts.Money(s.CashCents, showCents: false);
            _cash.EnableInClassList("negative", s.CashCents < 0);
            _mrr.text = Texts.Money(Mrr(s), showCents: false);
            _reputation.text = s.Reputation.ToString();
            _clients.text = s.Clients.Count.ToString();
            _satisfaction.text = s.Clients.Count > 0 ? $"{AverageSatisfaction(s):0}" : "-";
            _staff.text = $"{s.Employees.Count}/{sim.OfficeCapacity}";
            var (loadText, loadClass) = LoadText(sim);
            _load.text = loadText;
            _load.EnableInClassList("warn", loadClass == "warn");
            _load.EnableInClassList("bad", loadClass == "bad");
            for (int i = 0; i < _speedButtons.Length; i++) _speedButtons[i].EnableInClassList("selected", _ctl.SpeedIndex == i);
        }

        private void RefreshAlert(Simulation sim)
        {
            TechnicalNoteState urgent = null;
            foreach (var n in sim.State.TechnicalNotes)
            {
                if (n.Status == TechnicalNoteStatus.Overdue) { urgent = n; break; }
                if (n.Status == TechnicalNoteStatus.Pending && (urgent == null || n.EffectiveAtMinutes < urgent.EffectiveAtMinutes)) urgent = n;
            }
            // A exigência do investidor só perde para uma nota técnica já vencida.
            if (Investors.AwaitsResponse(sim.State) && urgent?.Status != TechnicalNoteStatus.Overdue)
            {
                _alertPanel = HudPanel.Goals;
                _alertBar.RemoveFromClassList("hidden");
                _alertBar.AddToClassList("overdue");
                _alertText.text = $"O investidor exige uma resposta em {Texts.Days(sim.State.Investor.ResponseUntilMinutes - sim.State.NowMinutes)}: cortar gastos ou manter a meta. Se falhar de novo, você perde o comando.";
                return;
            }
            _alertPanel = HudPanel.Fiscal;
            if (urgent == null)
            {
                _alertBar.AddToClassList("hidden");
                return;
            }
            var task = FindTask(sim.State, urgent.TaskId);
            string progress = task != null ? Texts.Percent(task.Progress / Math.Max(1e-9, task.EffortPoints)) : "-";
            bool overdue = urgent.Status == TechnicalNoteStatus.Overdue;
            _alertBar.RemoveFromClassList("hidden");
            _alertBar.EnableInClassList("overdue", overdue);
            long left = urgent.EffectiveAtMinutes - sim.State.NowMinutes;
            _alertText.text = overdue
                ? $"NT {urgent.Code} VENCIDA: as notas dos clientes estão sendo rejeitadas. Entrega em {progress}. Priorize no Backlog!"
                : $"NT {urgent.Code} ({Texts.Name(urgent.TemplateId)}) entra em vigência em {Texts.Date(new GameTime(urgent.EffectiveAtMinutes))} (faltam {Texts.Days(left)}). Entrega: {progress}.";
        }

        private void RefreshSelection(Simulation sim)
        {
            var e = _selected != null ? sim.State.Employees.Find(x => x.Id == _selected.EmployeeId) : null;
            _selectionCard.EnableInClassList("hidden", e == null);
            if (e == null) return;
            var task = e.CurrentTaskId != 0 ? FindTask(sim.State, e.CurrentTaskId) : null;
            double onboarding = WorkSystem.OnboardingFactor(sim.Config, e, sim.Now);
            _selectionTitle.text = e.Name + (e.IsFounder ? " (fundador)" : $" ({Texts.Role(e.Role)})");
            var sb = new StringBuilder();
            sb.Append("Habilidade ").Append(e.Skill).Append(" · energia ").Append($"{e.Energy:0}%");
            if (!e.IsFounder) sb.Append(" · moral ").Append($"{e.Morale:0}");
            sb.Append('\n');
            sb.Append("Custo mensal: ").Append(Texts.Money(FinanceSystem.MonthlyCost(sim.Config, e).Cents, showCents: false)).Append('\n');
            if (onboarding < 0.999) sb.Append("Em integração: rende ").Append(Texts.Percent(onboarding)).Append('\n');
            sb.Append(task != null ? $"Trabalhando em: {TaskTitle(sim.State, task)} ({Texts.Percent(task.Progress / task.EffortPoints)})" : People.IsSelling(sim.State, e) ? "Vendendo." : "Sem tarefa: não há nada no Backlog para esta pessoa.");
            _selectionBody.text = sb.ToString();
        }

        // ---------- painéis ----------

        private void RefreshPanel(Simulation sim)
        {
            if (_openPanel == HudPanel.None) return;
            string key = _generation + "|" + PanelKey(sim);
            if (key == _panelKey)
            {
                foreach (var r in _refreshers) r();
                return;
            }
            _panelKey = key;
            _refreshers.Clear();
            float scroll = _panelScroll.scrollOffset.y;
            _panelScroll.Clear();
            switch (_openPanel)
            {
                case HudPanel.Backlog: BuildBacklog(sim); break;
                case HudPanel.Team: BuildTeam(sim); break;
                case HudPanel.Office: BuildOffice(sim); break;
                case HudPanel.Clients: BuildClients(sim); break;
                case HudPanel.Fiscal: BuildFiscal(sim); break;
                case HudPanel.Finance: BuildFinance(sim); break;
                case HudPanel.Goals: BuildGoals(sim); break;
                case HudPanel.Products: BuildProducts(sim); break;
                case HudPanel.Investments: BuildInvestments(sim); break;
            }
            _panelScroll.schedule.Execute(() => _panelScroll.scrollOffset = new Vector2(0f, scroll));
        }

        private string PanelKey(Simulation sim)
        {
            var s = sim.State;
            var sb = new StringBuilder();
            switch (_openPanel)
            {
                case HudPanel.Backlog:
                    foreach (var t in OpenTasks(s).Take(MaxRows))
                        sb.Append(t.Id).Append(':').Append(t.Priority).Append(':').Append(t.AssigneeId).Append(':')
                          .Append(t.OutsourcedUntilMinutes != 0 ? 'f' : CanOutsource(sim, t) ? 'y' : 'n').Append(',');
                    sb.Append('#').Append(OpenTasks(s).Count()).Append('|').Append(sim.OutsourcedCount);
                    break;
                case HudPanel.Team:
                    sb.Append(s.FounderFocus).Append('|');
                    foreach (var e in s.Employees) sb.Append(e.Id).Append(':').Append(e.CurrentTaskId).Append(e.Role).Append(',');
                    sb.Append(_roleEditId).Append('|').Append(s.Benefits.Count);
                    sb.Append('|');
                    foreach (var c in s.Candidates) sb.Append(c.Id).Append(CanAfford(sim, sim.Config.RecruitmentCostCents) ? 'y' : 'n').Append(',');
                    sb.Append('|').Append(_pendingFireId).Append('|').Append(sim.OfficeCapacity);
                    break;
                case HudPanel.Clients:
                    // Os números vivem em atualizadores; a lista dos menos satisfeitos muda devagar: reconstrói a cada 3 s.
                    sb.Append(s.MonthlySignupLimit).Append('|').Append(s.Product.IsMarketReady).Append('|').Append((int)Time.unscaledTime / 3);
                    break;
                case HudPanel.Finance:
                    sb.Append(s.LoanInstallmentsLeft).Append('|').Append(_ctl.MonthHistory.Count).Append('|')
                      .Append(FinanceSystem.LoanLimitCents(sim.Config, s) / 100_000).Append('|').Append(CanAfford(sim, s.LoanBalanceCents)).Append('|')
                      .Append(s.Employees.Count).Append('|').Append(s.OfficeTier).Append('|').Append(s.InfraLevel).Append('|')
                      .Append(s.AdBudgetLevel).Append(s.AccountantPartnership ? 'P' : '-').Append(s.MarketingAccruedCents > 0 ? 'a' : '-').Append(s.Benefits.Count).Append(s.CompletedProjects.Count)
                      .Append('|').Append(Investors.IsActive(s));
                    break;
                case HudPanel.Goals:
                    var inv = s.Investor;
                    sb.Append(s.OfficeTier).Append('|').Append(s.CompletedGoals.Count).Append('|').Append(_pendingInvestor).Append('|')
                      .Append(inv.RoundsTaken.Count).Append(inv.Equity > 0 ? 'I' : '-').Append(inv.Pressure).Append('|').Append(inv.GoalEndsAtMinutes)
                      .Append(inv.Austerity ? 'C' : '-').Append(Investors.AwaitsResponse(s) ? 'R' : '-').Append(CanAfford(sim, Investors.BuybackCents(sim.Config, s)) ? 'y' : 'n');
                    foreach (var round in sim.Config.InvestorRounds) sb.Append('|').Append(Investors.BlockReason(s, round));
                    break;
                case HudPanel.Office:
                    sb.Append(s.OfficeTier).Append('|').Append(NextTier(sim) is OfficeTierDefinition next && s.CashCents >= next.UpgradeCostCents);
                    break;
                case HudPanel.Products:
                    foreach (var l in sim.Config.ProductLines)
                        sb.Append(ProductLines.IsLaunched(s, l.Id) ? 'L' : ProductLines.IsInDevelopment(s, l.Id) ? 'D' : 'A')
                          .Append(ProductLines.BlockReason(sim.Config, s, l) ?? "ok").Append(',');
                    // Contagem de módulos e clientes/dia mudam sem mudar a estrutura: reconstrói a cada 5 s.
                    sb.Append('|').Append((int)Time.unscaledTime / 5);
                    break;
                case HudPanel.Investments:
                    sb.Append(_investFront).Append('|').Append(s.CompletedProjects.Count).Append('|');
                    foreach (var p in sim.Config.OperationProjects)
                        sb.Append(Operations.IsInDevelopment(s, p.Id) ? 'D' : Operations.BlockReason(sim.Config, s, p) ?? "ok").Append(',');
                    // Estimativas mudam com a carteira: reconstrói a cada 5 s.
                    sb.Append('|').Append((int)Time.unscaledTime / 5).Append('|');
                    sb.Append(s.InfraLevel).Append('|').Append(s.Clients.Count).Append('|').Append(s.AdBudgetLevel).Append(s.AccountantPartnership ? 'P' : '-').Append('|');
                    foreach (var p in sim.Config.PricingPlans)
                        sb.Append(s.OfferedPlans.Contains(p.Id) ? 'O' : '-').Append(s.Reputation >= p.RequiredReputation ? 'y' : 'n');
                    sb.Append('|').Append(s.FairRegistrations.Count);
                    foreach (var f in sim.Config.Fairs) sb.Append(CanAfford(sim, f.CostCents) ? 'y' : 'n');
                    sb.Append('|').Append(CanAfford(sim, sim.Config.TrainingCostCents)).Append('|');
                    foreach (var e in s.Employees) sb.Append(e.Id).Append(':').Append(e.Skill).Append(sim.CanTrainNow(e) ? 't' : 'w').Append(e.MonthlySalaryCents).Append(',');
                    sb.Append('|').Append(string.Join(",", s.Benefits));
                    int nextInfra = s.InfraLevel + 1;
                    sb.Append('|').Append(nextInfra < sim.Config.InfraLevels.Count && CanAfford(sim, sim.Config.InfraLevels[nextInfra].UpgradeCostCents));
                    break;
                default:
                    // Painéis só de leitura: reconstrói uma vez por segundo.
                    sb.Append((int)Time.unscaledTime);
                    break;
            }
            return sb.ToString();
        }

        private void BuildBacklog(Simulation sim)
        {
            var s = sim.State;
            _panelTitle.text = "Backlog";
            _panelSubtitle.text = "A equipe pega sempre a tarefa de maior prioridade. Use - e + para reordenar. Fiscal (Notas Técnicas) tem prazo legal; suporte tem SLA de " + sim.Config.SupportSlaDays + $" dias. Apertou? Pague um freelancer (até {sim.Config.FreelanceMaxConcurrent} ao mesmo tempo, pagamento adiantado).";
            KvLive("Fila atual", () =>
            {
                double weeks = Workload.BacklogWeeks(sim.Config, s, sim.Now);
                if (double.IsInfinity(weeks)) return ("ninguém programando", "bad");
                return ($"{Texts.Decimal(weeks, "0.0")} semana(s) de trabalho da equipe", weeks > 2 ? "bad" : weeks > 1 ? "warn" : null);
            });
            var legend = E("legend");
            foreach (TaskKind k in new[] { TaskKind.Regulatory, TaskKind.Bug, TaskKind.Support, TaskKind.Feature })
            {
                var item = E("legend-item");
                item.Add(Chip(k));
                legend.Add(item);
            }
            _panelScroll.Add(legend);

            var tasks = OpenTasks(s).ToList();
            if (tasks.Count == 0) _panelScroll.Add(L("Nada no backlog. A equipe está livre.", "row-detail"));
            var names = s.Employees.ToDictionary(e => e.Id, e => e.Name);
            foreach (var t in tasks.Take(MaxRows))
            {
                var task = t;
                var row = E("row");
                row.Add(Chip(task.Kind));
                var main = E("row-main");
                main.Add(L(TaskTitle(s, task), "row-title"));
                var detail = L(string.Empty, "row-detail");
                main.Add(detail);
                var bar = Bar(out var fill);
                main.Add(bar);
                row.Add(main);
                row.Add(B("-", () => _ctl.Run(() => sim.Execute(new SetTaskPriorityCommand(task.Id, task.Priority - 1))), "btn", "small"));
                row.Add(L("P" + task.Priority, "priority"));
                row.Add(B("+", () => _ctl.Run(() => sim.Execute(new SetTaskPriorityCommand(task.Id, task.Priority + 1))), "btn", "small"));
                if (task.OutsourcedUntilMinutes == 0 && !task.MakesProductMarketReady)
                {
                    var freela = B("Freela", () => _ctl.Run(() => sim.Execute(new OutsourceTaskCommand(task.Id))), "btn", "small");
                    freela.SetEnabled(CanOutsource(sim, task));
                    row.Add(freela);
                }
                _panelScroll.Add(row);

                void Refresh()
                {
                    double p = task.Progress / Math.Max(1e-9, task.EffortPoints);
                    SetBar(fill, p, "progress");
                    if (task.OutsourcedUntilMinutes != 0)
                    {
                        detail.text = $"Com freelancer · entrega em {Texts.Date(new GameTime(task.OutsourcedUntilMinutes))}";
                        return;
                    }
                    string quote = string.Empty;
                    if (!task.MakesProductMarketReady)
                    {
                        var (cost, days) = Simulation.FreelanceQuote(sim.Config, task);
                        quote = $" · freela {Texts.Money(cost, false)} em {days}d";
                    }
                    string who = task.AssigneeId != 0 && names.TryGetValue(task.AssigneeId, out var n) ? n : "na fila";
                    string age = Texts.Days(s.NowMinutes - task.CreatedAtMinutes);
                    string sla = string.Empty;
                    if (task.Kind == TaskKind.Support)
                    {
                        long slaLeft = task.CreatedAtMinutes + sim.Config.SupportSlaDays * (long)GameTime.MinutesPerDay - s.NowMinutes;
                        sla = slaLeft < 0 ? " · SLA ESTOURADO" : $" · SLA em {Texts.Days(slaLeft)}";
                    }
                    detail.text = $"{Texts.Percent(p)} · {who} · aberta há {age}{sla}{quote}";
                }
                Refresh();
                _refreshers.Add(Refresh);
            }
            if (tasks.Count > MaxRows) _panelScroll.Add(L($"+ {tasks.Count - MaxRows} tarefas de menor prioridade", "row-detail"));
        }

        private void BuildTeam(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelTitle.text = "Equipe";
            bool full = s.Employees.Count >= sim.OfficeCapacity;
            _panelSubtitle.text = $"{s.Employees.Count} de {sim.OfficeCapacity} lugares ocupados. Custo de folha: salário + {Texts.Percent(cfg.PayrollChargesRate)} de encargos + {Texts.Money(cfg.EmployeeOverheadMonthlyCents, false)} de estrutura por pessoa. Novos contratados rendem {Texts.Percent(cfg.OnboardingStartProductivity)} no início e chegam a 100% em {cfg.OnboardingDays} dias.";

            _panelScroll.Add(L("Foco do fundador", "section-title"));
            var focusRow = E("row");
            focusRow.style.borderBottomWidth = 0;
            foreach (FounderFocus f in new[] { FounderFocus.Development, FounderFocus.Support, FounderFocus.Sales })
            {
                var focus = f;
                var b = B(Texts.Focus(focus), () => _ctl.Run(() => sim.Execute(new SetFounderFocusCommand(focus))), "btn", "small");
                b.EnableInClassList("selected", s.FounderFocus == focus);
                focusRow.Add(b);
            }
            _panelScroll.Add(focusRow);
            _panelScroll.Add(L($"{Texts.Focus(s.FounderFocus)}: {Texts.FocusHelp(s.FounderFocus)}.", "row-detail"));

            _panelScroll.Add(L("Pessoas", "section-title"));
            long perPerson = People.BenefitsPerPersonCents(cfg, s);
            if (perPerson > 0) _panelScroll.Add(L($"Benefícios somam {Texts.Money(perPerson, false)}/mês por contratado, fora dos valores abaixo.", "row-detail"));
            foreach (var emp in s.Employees)
            {
                var e = emp;
                var row = E("row");
                var main = E("row-main");
                main.Add(L(e.Name + (e.IsFounder ? " (fundador)" : $" · {Texts.Role(e.Role)}{(e.IsIntern ? " (estágio)" : string.Empty)}"), "row-title"));
                var detail = L(string.Empty, "row-detail");
                main.Add(detail);
                var bar = Bar(out var fill);
                main.Add(bar);
                row.Add(main);
                if (!e.IsFounder)
                {
                    row.Add(B(_roleEditId == e.Id ? "Fechar" : "Papel", () => { _roleEditId = _roleEditId == e.Id ? 0 : e.Id; _panelKey = null; _nextTick = 0f; }, "btn", "small"));
                    long severance = e.IsIntern ? 0 : (long)Math.Round(e.MonthlySalaryCents * cfg.SeveranceSalaries);
                    if (_pendingFireId == e.Id)
                        row.Add(B($"Confirmar ({Texts.Money(severance, false)})", () => { _pendingFireId = 0; _ctl.Run(() => sim.Execute(new FireEmployeeCommand(e.Id))); }, "btn", "small", "danger"));
                    else
                        row.Add(B("Demitir", () => { _pendingFireId = e.Id; _pendingFireUntil = Time.unscaledTime + 4f; _panelKey = null; _nextTick = 0f; }, "btn", "small"));
                }
                _panelScroll.Add(row);
                if (!e.IsFounder && _roleEditId == e.Id) AddRolePicker(sim, e);

                void Refresh()
                {
                    var task = e.CurrentTaskId != 0 ? FindTask(s, e.CurrentTaskId) : null;
                    double onboarding = WorkSystem.OnboardingFactor(cfg, e, sim.Now);
                    string doing = task != null ? TaskTitle(s, task)
                        : People.IsSelling(s, e) ? "vendendo" : "sem tarefa";
                    string morale = e.IsFounder ? string.Empty : $" · moral {e.Morale:0}";
                    string ramp = onboarding < 0.999 ? $" · integração {Texts.Percent(onboarding)}" : string.Empty;
                    string contract = e.IsIntern ? $" · rende {Texts.Percent(cfg.InternWorkFactor)} · contrato até {Texts.Date(new GameTime(e.ContractEndsAtMinutes))}" : string.Empty;
                    detail.text = $"Habilidade {e.Skill}{morale} · {Texts.Money(FinanceSystem.MonthlyCost(cfg, e).Cents, false)}/mês{ramp}{contract} · {doing}";
                    detail.EnableInClassList("bad", !e.IsFounder && e.Morale < cfg.MoraleRiskThreshold);
                    SetBar(fill, e.Energy / 100.0);
                }
                Refresh();
                _refreshers.Add(Refresh);
            }

            _panelScroll.Add(L("Candidatos (novos currículos toda segunda-feira)", "section-title"));
            if (s.Candidates.Count == 0) _panelScroll.Add(L("Nenhum candidato no momento.", "row-detail"));
            bool canPay = CanAfford(sim, cfg.RecruitmentCostCents);
            foreach (var cand in s.Candidates.OrderByDescending(c => c.Skill))
            {
                var c = cand;
                var row = E("row");
                var main = E("row-main");
                main.Add(L($"{c.Name} · {Texts.Role(c.Role)}{(c.IsIntern ? " (estágio)" : string.Empty)}", "row-title"));
                long total = FinanceSystem.MonthlyCost(cfg, new EmployeeState { MonthlySalaryCents = c.MonthlySalaryCents, IsIntern = c.IsIntern }).Cents;
                string terms = c.IsIntern
                    ? $"bolsa {Texts.Money(c.MonthlySalaryCents, false)} (custo total {Texts.Money(total, false)}/mês, sem encargos nem rescisão) · rende {Texts.Percent(cfg.InternWorkFactor)} · contrato de {cfg.InternContractDays} dias"
                    : $"pede {Texts.Money(c.MonthlySalaryCents, false)} (custo total {Texts.Money(total, false)}/mês)";
                main.Add(L($"Habilidade {c.Skill} · {terms} · sai em {Texts.Days(Math.Max(0, c.ExpiresAtMinutes - s.NowMinutes))}", "row-detail"));
                row.Add(main);
                var hire = B($"Contratar ({Texts.Money(cfg.RecruitmentCostCents, false)})", () => _ctl.Run(() => sim.Execute(new HireCandidateCommand(c.Id))), "btn", "small", "primary");
                hire.SetEnabled(!full && canPay && !s.Investor.Austerity);
                hire.tooltip = s.Investor.Austerity ? "O plano de cortes proíbe contratar neste trimestre." : full ? "Escritório lotado: mude para um espaço maior." : canPay ? string.Empty : "Caixa insuficiente.";
                row.Add(hire);
                _panelScroll.Add(row);
            }
            if (full) _panelScroll.Add(L("Escritório lotado: mude para um espaço maior na aba Escritório.", "row-detail", "warn"));
        }

        /// <summary>Botões de papel de um contratado, abertos pela linha dele no painel Equipe.</summary>
        private void AddRolePicker(Simulation sim, EmployeeState e)
        {
            var row = E("row");
            row.style.borderBottomWidth = 0;
            foreach (EmployeeRole r in Enum.GetValues(typeof(EmployeeRole)))
            {
                var role = r;
                var b = B(Texts.Role(role), () => { _roleEditId = 0; _ctl.Run(() => sim.Execute(new SetEmployeeRoleCommand(e.Id, role))); }, "btn", "small");
                b.EnableInClassList("selected", e.Role == role);
                row.Add(b);
            }
            _panelScroll.Add(row);
            _panelScroll.Add(L($"{Texts.Role(e.Role)}: {Texts.RoleHelp(e.Role)}. Trocar recomeça a integração ({Texts.Percent(sim.Config.OnboardingStartProductivity)} de rendimento, {sim.Config.OnboardingDays} dias) e não muda o salário.", "row-detail"));
        }

        private void BuildOffice(Simulation sim)
        {
            var s = sim.State;
            var tiers = sim.Config.OfficeTiers;
            var current = tiers[Mathf.Clamp(s.OfficeTier, 0, tiers.Count - 1)];
            _panelTitle.text = "Escritório";
            _panelSubtitle.text = "Mais espaço permite contratar mais gente, mas o aluguel entra nas despesas todo mês.";
            _panelScroll.Add(L("Atual: " + Texts.Office(current.Id), "section-title"));
            Kv("Lugares", current.Capacity.ToString());
            Kv("Aluguel", Texts.Money(current.MonthlyRentCents, false) + "/mês");
            Kv("Ocupação", $"{s.Employees.Count}/{current.Capacity}");

            var next = NextTier(sim);
            if (next == null)
            {
                _panelScroll.Add(L("Você já está no maior espaço disponível.", "section-title"));
                return;
            }
            _panelScroll.Add(L("Próximo: " + Texts.Office(next.Id), "section-title"));
            Kv("Lugares", next.Capacity.ToString());
            Kv("Aluguel", Texts.Money(next.MonthlyRentCents, false) + "/mês");
            Kv("Custo da mudança", Texts.Money(next.UpgradeCostCents, false));
            var button = B("Mudar de escritório", () => _ctl.Run(() => sim.Execute(new UpgradeOfficeCommand())), "btn", "primary", "menu-btn");
            button.SetEnabled(s.CashCents >= next.UpgradeCostCents);
            _panelScroll.Add(button);
            if (s.CashCents < next.UpgradeCostCents) _panelScroll.Add(L($"Faltam {Texts.Money(next.UpgradeCostCents - s.CashCents, false)} em caixa.", "row-detail", "warn"));
        }

        private void BuildClients(Simulation sim)
        {
            var s = sim.State;
            _panelTitle.text = "Clientes";
            _panelSubtitle.text = "Satisfação cai com chamados fora do SLA e com Notas Técnicas vencidas; abaixo de 30, o cliente pode cancelar no início do mês. Satisfação média alta traz indicação (reputação).";
            KvLive("Clientes ativos", () => (s.Clients.Count.ToString(), null));
            KvLive("Receita recorrente", () => (Texts.Money(Mrr(s), false) + "/mês", null));
            KvLive("Satisfação média", () => s.Clients.Count > 0 ? ($"{AverageSatisfaction(s):0}", AverageSatisfaction(s) < 50 ? "bad" : null) : ("-", null));
            KvLive("Cancelaram até hoje", () => (s.ChurnedClientsTotal.ToString(), null));
            if (!s.Product.IsMarketReady) _panelScroll.Add(L("O emissor ainda não está no mercado: termine o MVP no Backlog para começar a vender.", "row-detail", "warn"));

            var cfg = sim.Config;
            _panelScroll.Add(L("Capacidade de atendimento", "section-title"));
            _panelScroll.Add(L("Carga = trabalho que a carteira gera por semana (bugs, chamados, pedidos, Notas Técnicas) dividido pelo que a equipe entrega. Acima de 100%, o backlog cresce, o SLA estoura e a satisfação cai.", "row-detail"));
            KvLive("Carga da equipe", () => LoadText(sim));
            KvLive("A equipe atual aguenta até", () =>
            {
                int saturation = Workload.SaturationClients(cfg, s, sim.Now);
                if (saturation < 0) return ("-", null);
                return ($"{saturation} clientes", saturation <= s.Clients.Count ? "bad" : saturation * 0.8 <= s.Clients.Count ? "warn" : null);
            });

            _panelScroll.Add(L("Limite de vendas", "section-title"));
            _panelScroll.Add(L($"Feche as vendas para não aceitar mais clientes do que a equipe aguenta. Quem chega além do limite vai para a fila de espera (até {cfg.WaitlistMax}) e entra no mês seguinte; metade da fila desiste a cada virada de mês e a cada {cfg.WaitlistGiveUpsPerReputationLoss} desistências a reputação cai 1 ponto.", "row-detail"));
            int limit = s.MonthlySignupLimit;
            var limitRow = E("row");
            limitRow.style.borderBottomWidth = 0;
            var limitMain = E("row-main");
            limitMain.Add(L(limit == 0 ? "Sem limite" : $"Até {limit} cliente(s) novo(s) por mês", "row-title"));
            var limitDetail = L(string.Empty, "row-detail");
            limitMain.Add(limitDetail);
            limitRow.Add(limitMain);
            var minus = B("-", () => _ctl.Run(() => sim.Execute(new SetSignupLimitCommand(limit <= 1 ? 1 : limit - 1))), "btn", "small");
            minus.SetEnabled(limit != 1);
            limitRow.Add(minus);
            limitRow.Add(B("+", () => _ctl.Run(() => sim.Execute(new SetSignupLimitCommand(limit == 0 ? SignupLimitStart : limit + 1))), "btn", "small"));
            var unlimited = B("Sem limite", () => _ctl.Run(() => sim.Execute(new SetSignupLimitCommand(0))), "btn", "small");
            unlimited.SetEnabled(limit != 0);
            limitRow.Add(unlimited);
            _panelScroll.Add(limitRow);
            void RefreshLimit()
            {
                string month = s.MonthlySignupLimit == 0 ? $"{s.SignupsThisMonth} assinatura(s) neste mês" : $"{s.SignupsThisMonth} de {s.MonthlySignupLimit} vagas usadas neste mês";
                limitDetail.text = $"{month} · fila de espera: {s.Waitlist.Count}/{cfg.WaitlistMax}";
                limitDetail.EnableInClassList("warn", s.Waitlist.Count > 0);
            }
            RefreshLimit();
            _refreshers.Add(RefreshLimit);

            var tickets = new Dictionary<int, int>();
            foreach (var t in s.Tasks)
                if (t.Kind == TaskKind.Support && t.Status != TaskStatus.Done && t.ClientId != 0)
                    tickets[t.ClientId] = tickets.TryGetValue(t.ClientId, out var n) ? n + 1 : 1;

            _panelScroll.Add(L("Menos satisfeitos primeiro", "section-title"));
            foreach (var c in s.Clients.OrderBy(c => c.Satisfaction).Take(MaxRows))
            {
                var row = E("row");
                var main = E("row-main");
                main.Add(L($"{c.Name} · {c.Satisfaction:0}", "row-title"));
                int open = tickets.TryGetValue(c.Id, out var count) ? count : 0;
                main.Add(L($"{Texts.Name(c.SegmentId)} · plano {Texts.Name(c.PlanId)} · {Texts.Money(c.MonthlyFeeCents, false)}/mês · desde {Texts.Date(new GameTime(c.SignedAtMinutes))} · {open} chamado(s) aberto(s)", "row-detail"));
                var bar = Bar(out var fill);
                SetBar(fill, c.Satisfaction / 100.0);
                main.Add(bar);
                row.Add(main);
                _panelScroll.Add(row);
            }
        }

        private void BuildFiscal(Simulation sim)
        {
            var s = sim.State;
            _panelTitle.text = "Fisco: Notas Técnicas";
            _panelSubtitle.text = "A SEFAZ publica Notas Técnicas com data de vigência. Se o emissor não estiver atualizado até lá, as notas dos clientes passam a ser rejeitadas: satisfação despenca, chamados disparam e a reputação cai.";
            if (s.TechnicalNotes.Count == 0) _panelScroll.Add(L("Nenhuma Nota Técnica publicada ainda.", "row-detail"));
            foreach (var n in s.TechnicalNotes.OrderByDescending(n => n.PublishedAtMinutes).Take(MaxRows))
            {
                var row = E("row");
                var main = E("row-main");
                main.Add(L($"NT {n.Code}: {Texts.Name(n.TemplateId)}", "row-title"));
                string status;
                string cls;
                switch (n.Status)
                {
                    case TechnicalNoteStatus.Delivered: status = "entregue no prazo"; cls = "good"; break;
                    case TechnicalNoteStatus.DeliveredLate: status = "entregue com atraso"; cls = "warn"; break;
                    case TechnicalNoteStatus.Overdue: status = "VENCIDA: clientes com rejeição"; cls = "bad"; break;
                    default: status = $"pendente · faltam {Texts.Days(Math.Max(0, n.EffectiveAtMinutes - s.NowMinutes))}"; cls = "warn"; break;
                }
                main.Add(L($"Publicada em {Texts.Date(new GameTime(n.PublishedAtMinutes))} · vigência {Texts.Date(new GameTime(n.EffectiveAtMinutes))}", "row-detail"));
                main.Add(L(status, "row-detail", cls));
                var task = FindTask(s, n.TaskId);
                if (task != null && task.Status != TaskStatus.Done)
                {
                    var bar = Bar(out var fill);
                    SetBar(fill, task.Progress / Math.Max(1e-9, task.EffortPoints), n.Status == TechnicalNoteStatus.Overdue ? "bad" : "warn");
                    main.Add(bar);
                }
                row.Add(main);
                _panelScroll.Add(row);
            }
        }

        private void BuildProducts(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelTitle.text = "Produtos";
            _panelSubtitle.text = "Cada linha é outro documento fiscal. Desenvolver custa caixa (homologação, certificados, consultoria) e tempo da equipe. Depois do lançamento, a linha abre mercado (mais clientes por dia) e os clientes satisfeitos contratam o módulo, que soma na mensalidade. Os segmentos que a linha atende contratam bem mais; o plano Básico não aceita módulos.";
            Kv("Emissor de NF-e", s.Product.IsMarketReady ? $"no mercado · v{s.Product.Version}" : "em desenvolvimento", s.Product.IsMarketReady ? "good" : "warn");
            Kv("Clientes novos esperados por mês", PerMonth(Commercial.ExpectedClientsPerDay(cfg, s, sim.Now)));

            _panelScroll.Add(L("Linhas de produto", "section-title"));
            foreach (var def in cfg.ProductLines)
            {
                var line = def;
                var row = E("row");
                var main = E("row-main");
                main.Add(L(Texts.Name(line.Id), "row-title"));
                main.Add(L($"+{Texts.Money(line.AddOnFeeCents, false)}/mês por cliente · ≈ {PerMonth(line.LeadBonusPerDay)} interessados/mês · {line.DevelopmentEffort:0} pontos de trabalho", "row-detail"));
                main.Add(L("Atende: " + SegmentList(line.SegmentWeights), "row-detail"));
                var status = L(string.Empty, "row-detail");
                main.Add(status);
                row.Add(main);

                var task = s.Tasks.FirstOrDefault(t => t.DefinitionId == line.Id && t.Status != TaskStatus.Done);
                if (ProductLines.IsLaunched(s, line.Id))
                {
                    int adopters = s.Clients.Count(c => c.AddOns.Contains(line.Id));
                    status.text = $"No mercado · {adopters} cliente(s) com o módulo · {Texts.Money((long)adopters * line.AddOnFeeCents, false)}/mês";
                    status.AddToClassList("good");
                }
                else if (task != null)
                {
                    var bar = Bar(out var fill);
                    main.Add(bar);
                    void Refresh()
                    {
                        double p = task.Progress / Math.Max(1e-9, task.EffortPoints);
                        SetBar(fill, p, "progress");
                        status.text = $"Em desenvolvimento · {Texts.Percent(p)} (prioridade P{task.Priority} no Backlog)";
                    }
                    Refresh();
                    _refreshers.Add(Refresh);
                }
                else
                {
                    string reason = ProductLines.BlockReason(cfg, s, line);
                    status.text = LineStatus(cfg, line, reason);
                    status.AddToClassList(reason == null ? "good" : "warn");
                    var start = B($"Desenvolver ({Texts.Money(line.LaunchCostCents, false)})", () => _ctl.Run(() => sim.Execute(new StartProductLineCommand(line.Id))), "btn", "small", "primary");
                    start.SetEnabled(reason == null);
                    row.Add(start);
                }
                _panelScroll.Add(row);
            }
        }

        private static string LineStatus(SimulationConfig cfg, ProductLineDefinition line, string reason)
        {
            switch (reason)
            {
                case null: return "Disponível para desenvolver.";
                case "product.not_ready": return "Bloqueada: lance o emissor de NF-e primeiro.";
                case "line.office_required": return $"Bloqueada: exige {Texts.Office(cfg.OfficeTiers[line.RequiredOfficeTier].Id)} ou maior.";
                case "line.requires_other": return $"Bloqueada: lance {Texts.Name(line.RequiresLineId)} antes.";
                case "cash.insufficient": return $"Caixa insuficiente: custa {Texts.Money(line.LaunchCostCents, false)}.";
                default: return reason;
            }
        }

        public enum InvestFront { Operations, Commercial, People }

        /// <summary>Abre o painel Investir numa frente (usado pelo play-test).</summary>
        public void OpenInvestments(InvestFront front)
        {
            _investFront = front;
            if (_openPanel == HudPanel.Investments) _panelKey = null; // Open() alternaria: aqui só troca a frente
            else Open(HudPanel.Investments);
        }

        /// <summary>Rola o painel aberto até uma fração da altura, 0 a 1 (usado pelo play-test para fotografar painéis longos).</summary>
        public void ScrollPanelTo(float fraction)
        {
            float max = Mathf.Max(0f, _panelScroll.contentContainer.layout.height - _panelScroll.contentViewport.layout.height);
            _panelScroll.scrollOffset = new Vector2(0f, max * Mathf.Clamp01(fraction));
        }

        private void BuildInvestments(Simulation sim)
        {
            _panelTitle.text = "Investimentos";
            _panelSubtitle.text = "Três frentes disputam o mesmo caixa. Operação reduz o custo de servir cada cliente; Comercial traz clientes; Pessoas faz a equipe render mais.";

            var tabs = E("row");
            tabs.style.borderBottomWidth = 0;
            foreach (var (front, label) in new[] { (InvestFront.Operations, "Operação"), (InvestFront.Commercial, "Comercial"), (InvestFront.People, "Pessoas") })
            {
                var f = front;
                var b = B(label, () => _investFront = f, "btn", "small");
                b.EnableInClassList("selected", _investFront == f);
                tabs.Add(b);
            }
            _panelScroll.Add(tabs);

            switch (_investFront)
            {
                case InvestFront.Operations: BuildOperationsFront(sim); break;
                case InvestFront.Commercial: BuildCommercialFront(sim); break;
                default: BuildPeopleFront(sim); break;
            }
        }

        private void BuildOperationsFront(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            var level = InfrastructureSystem.Level(cfg, s);
            int capacity = InfrastructureSystem.ClientCapacity(cfg, s);
            bool over = s.Clients.Count > capacity;
            _panelScroll.Add(L("Infraestrutura: " + Texts.Name(level.Id), "section-title"));
            Kv("Carga", $"{s.Clients.Count} de {capacity} clientes", over ? "bad" : null);
            if (capacity > level.ClientCapacity) Kv("Ganho com DevOps", $"+{capacity - level.ClientCapacity} clientes", "good");
            var load = Bar(out var loadFill);
            SetBar(loadFill, s.Clients.Count / (double)capacity, over ? "bad" : s.Clients.Count > capacity * 0.85 ? "warn" : "progress");
            _panelScroll.Add(load);
            Kv("Custo mensal", Texts.Money(level.MonthlyCostCents, false) + "/mês");
            double incident = InfrastructureSystem.IncidentChance(cfg, s);
            if (incident > 0) Kv("Risco de queda por dia", Texts.Percent(incident), "bad");
            int nextLevel = s.InfraLevel + 1;
            if (nextLevel < cfg.InfraLevels.Count)
            {
                var next = cfg.InfraLevels[nextLevel];
                _panelScroll.Add(L($"Próximo: {Texts.Name(next.Id)} · {next.ClientCapacity} clientes · {Texts.Money(next.MonthlyCostCents, false)}/mês", "row-detail"));
                var up = B($"Migrar ({Texts.Money(next.UpgradeCostCents, false)})", () => _ctl.Run(() => sim.Execute(new UpgradeInfraCommand())), "btn", "primary", "menu-btn");
                up.SetEnabled(CanAfford(sim, next.UpgradeCostCents));
                _panelScroll.Add(up);
            }
            else _panelScroll.Add(L("Infraestrutura no nível máximo.", "row-detail"));

            _panelScroll.Add(L("Projetos internos", "section-title"));
            _panelScroll.Add(L("Custam caixa e pontos da equipe (entram no Backlog) e valem para sempre depois de prontos. A estimativa usa a carteira de hoje: cresce junto com ela.", "row-detail"));
            double weeklyCapacity = Workload.WeeklyCapacity(cfg, s, sim.Now);
            foreach (var def in cfg.OperationProjects)
            {
                if (def.ChannelLeadsPerDay > 0) continue; // projeto comercial: fica na outra frente
                double saved = Operations.EstimatedWeeklyPointsSaved(cfg, s, def);
                AddProjectRow(sim, def, saved >= 1
                    ? $"Hoje pouparia ≈ {saved:0} pontos/semana" + (weeklyCapacity > 0 ? $" ({Texts.Percent(saved / weeklyCapacity)} da capacidade)" : string.Empty)
                    : "Hoje não pouparia pontos da equipe");
            }

            if (s.CompletedProjects.Count > 0)
            {
                _panelScroll.Add(L("Retorno realizado", "section-title"));
                _panelScroll.Add(L("Valores esperados: diferença de probabilidade a cada dia, não contagem de casos (o que não aconteceu não se observa).", "row-detail"));
                var report = s.Operations;
                KvLive("Este mês", () => (ReportLine(report.ThisMonth), (string)null));
                KvLive("Mês passado", () => (ReportLine(report.LastMonth), (string)null));
                KvLive("Desde o início", () => (ReportLine(report.Total), "good"));
                long tools = Operations.Effects(cfg, s).MonthlyCostCents;
                if (tools > 0) Kv("Ferramentas dos projetos", Texts.Money(tools, false) + "/mês");
            }
        }

        /// <summary>Projeto interno (operação ou canal): efeito, estimativa, andamento e botão de início.</summary>
        private void AddProjectRow(Simulation sim, OperationProjectDefinition p, string estimate)
        {
            var s = sim.State;
            var cfg = sim.Config;
            var row = E("row");
            var main = E("row-main");
            main.Add(L(Texts.Name(p.Id), "row-title"));
            string monthly = p.MonthlyCostCents > 0 ? $" · {Texts.Money(p.MonthlyCostCents, false)}/mês" : string.Empty;
            main.Add(L($"{ProjectEffect(p)} · {p.DevelopmentEffort:0} pontos{monthly}", "row-detail"));
            var status = L(string.Empty, "row-detail");
            main.Add(status);
            row.Add(main);

            var task = s.Tasks.FirstOrDefault(t => t.DefinitionId == p.Id && t.Status != TaskStatus.Done);
            if (Operations.IsDone(s, p.Id))
            {
                status.text = "Concluído · em operação";
                status.AddToClassList("good");
            }
            else if (task != null)
            {
                var bar = Bar(out var fill);
                main.Add(bar);
                void Refresh()
                {
                    double progress = task.Progress / Math.Max(1e-9, task.EffortPoints);
                    SetBar(fill, progress, "progress");
                    status.text = $"Em desenvolvimento · {Texts.Percent(progress)} (prioridade P{task.Priority} no Backlog)";
                }
                Refresh();
                _refreshers.Add(Refresh);
            }
            else
            {
                string reason = Operations.BlockReason(cfg, s, p);
                status.text = reason == null ? estimate + "." : ProjectStatus(cfg, p, reason) + " " + estimate + ".";
                status.AddToClassList(reason == null ? "good" : "warn");
                var start = B($"Iniciar ({Texts.Money(p.CostCents, false)})", () => _ctl.Run(() => sim.Execute(new StartOperationProjectCommand(p.Id))), "btn", "small", "primary");
                start.SetEnabled(reason == null);
                row.Add(start);
            }
            _panelScroll.Add(row);
        }

        private static string ReportLine(OperationsCounters c)
        {
            var parts = new List<string> { $"{c.PointsSaved:0} pontos" };
            if (c.TicketsAvoided >= 0.05) parts.Add($"{Texts.Decimal(c.TicketsAvoided, "0.#")} chamados");
            if (c.BugsAvoided >= 0.05) parts.Add($"{Texts.Decimal(c.BugsAvoided, "0.#")} bugs");
            if (c.IncidentsAvoided >= 0.05) parts.Add($"{Texts.Decimal(c.IncidentsAvoided, "0.#")} quedas");
            if (c.NoteDaysGained > 0) parts.Add($"+{c.NoteDaysGained} dias de NT");
            return string.Join(" · ", parts);
        }

        private static string ProjectEffect(OperationProjectDefinition p)
        {
            var parts = new List<string>();
            if (p.TicketRateFactor < 1) parts.Add($"−{Texts.Percent(1 - p.TicketRateFactor)} chamados");
            if (p.BugRateFactor < 1) parts.Add($"−{Texts.Percent(1 - p.BugRateFactor)} bugs");
            if (p.IncidentChanceFactor < 1) parts.Add($"−{Texts.Percent(1 - p.IncidentChanceFactor)} quedas de infra");
            if (p.IncidentPenaltyFactor < 1) parts.Add($"quedas doem {Texts.Percent(1 - p.IncidentPenaltyFactor)} menos");
            if (p.DeliverySpeedFactor > 1) parts.Add($"features e NTs {Texts.Percent(p.DeliverySpeedFactor - 1)} mais rápidas");
            if (p.ReputationPerRelease > 0) parts.Add($"+{p.ReputationPerRelease} reputação por lançamento");
            if (p.SatisfactionRecoveryBonus > 0) parts.Add($"+{Texts.Decimal(p.SatisfactionRecoveryBonus, "0.0#")} satisfação/dia");
            if (p.NoteExtraLeadDays > 0) parts.Add($"+{p.NoteExtraLeadDays} dias de prazo em cada NT");
            if (p.ChannelLeadsPerDay > 0) parts.Add($"canal permanente: ≈ {PerMonth(p.ChannelLeadsPerDay)} interessados/mês");
            return string.Join(" · ", parts);
        }

        private static string ProjectStatus(SimulationConfig cfg, OperationProjectDefinition p, string reason)
        {
            switch (reason)
            {
                case "product.not_ready": return "Bloqueado: lance o emissor de NF-e primeiro.";
                case "project.office_required": return $"Bloqueado: exige {Texts.Office(cfg.OfficeTiers[p.RequiredOfficeTier].Id)} ou maior.";
                case "project.requires_other": return $"Bloqueado: conclua {Texts.Name(p.RequiresProjectId)} antes.";
                case "cash.insufficient": return $"Caixa insuficiente: custa {Texts.Money(p.CostCents, false)}.";
                default: return reason;
            }
        }

        private void BuildCommercialFront(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            bool ready = s.Product.IsMarketReady;
            if (!ready) _panelScroll.Add(L("Lance o emissor de NF-e para começar a vender.", "row-detail", "warn"));
            var sources = Commercial.Sources(cfg, s, sim.Now);
            Kv("Interessados esperados por mês", PerMonth(ClientSystem.ExpectedLeadsPerDay(cfg, s, sim.Now)));
            Kv("Fecham com os planos à venda", PerMonth(Commercial.ExpectedClientsPerDay(cfg, s, sim.Now)));
            KvLive("Carga da equipe", () => LoadText(sim));
            _panelScroll.Add(L("Cliente novo também é carga: confira antes de investir em vendas.", "row-detail"));

            BuildPlans(sim);
            BuildChannelTable(sim, sources);
            BuildAds(sim, ready);
            BuildFairs(sim);

            _panelScroll.Add(L("Projeto comercial", "section-title"));
            foreach (var project in cfg.OperationProjects)
                if (project.ChannelLeadsPerDay > 0)
                    AddProjectRow(sim, project, "Traz " + SegmentList(Commercial.ChannelSegments(cfg, project.ChannelId)));
        }

        private void BuildPlans(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelScroll.Add(L("Planos à venda", "section-title"));
            _panelScroll.Add(L("Vale para clientes novos; quem já assinou mantém o plano. Sem o plano barato, parte dos interessados desiste e parte aceita pagar mais.", "row-detail"));
            foreach (var def in cfg.PricingPlans)
            {
                var plan = def;
                bool offered = s.OfferedPlans.Contains(plan.Id);
                var row = E("row");
                var main = E("row-main");
                main.Add(L(Texts.Name(plan.Id), "row-title"));
                main.Add(L($"mensalidade ×{Texts.Decimal(plan.FeeFactor, "0.00")} · chamados ×{Texts.Decimal(plan.TicketFactor, "0.0")} · atraso no suporte pesa ×{Texts.Decimal(plan.SlaPenaltyFactor, "0.0")}{(plan.AllowsAddOns ? string.Empty : " · sem módulos")}", "row-detail"));
                int clients = 0;
                foreach (var c in s.Clients) if (c.PlanId == plan.Id) clients++;
                string reason = Commercial.PlanBlockReason(cfg, s, plan.Id, !offered);
                string blocked = reason == "plan.reputation_required" ? $" · exige reputação {plan.RequiredReputation}"
                    : reason == "plan.last_offered" ? " · é o único à venda" : string.Empty;
                main.Add(L($"{(offered ? "À venda" : "Fora de venda")} · {clients} cliente(s){blocked}", "row-detail", offered ? "good" : "warn"));
                row.Add(main);
                var toggle = B(offered ? "Retirar" : "Oferecer", () => _ctl.Run(() => sim.Execute(new SetPlanOfferedCommand(plan.Id, !offered))), "btn", "small");
                if (!offered) toggle.AddToClassList("primary");
                toggle.SetEnabled(reason == null);
                row.Add(toggle);
                _panelScroll.Add(row);
            }
        }

        private void BuildChannelTable(Simulation sim, List<LeadSource> sources)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelScroll.Add(L("Canais", "section-title"));
            _panelScroll.Add(L("CAC = custo por cliente trazido. \"Se paga em\" compara o CAC com a mensalidade sem imposto, sem descontar o custo de atender.", "row-detail"));
            foreach (string id in Commercial.AllChannels)
            {
                double perDay = 0;
                foreach (var source in sources)
                    if (source.ChannelId == id) perDay += source.LeadsPerDay * Commercial.Conversion(cfg, s, source.Segments).conversion;
                var stats = Commercial.FindStats(s, id);
                if (perDay <= 0 && stats == null) continue;
                var row = E("row");
                var main = E("row-main");
                main.Add(L(Texts.Name(id), "row-title"));
                string history = stats == null ? "ninguém ainda" : $"{stats.ClientsThisMonth} neste mês · {stats.ClientsLastMonth} no mês passado · {stats.ClientsTotal} no total";
                main.Add(L($"Ritmo atual: ≈ {PerMonth(perDay)} clientes/mês · trouxe {history}", "row-detail"));
                if (stats != null && stats.SpentTotalCents > 0)
                {
                    var cac = Commercial.CacCents(stats);
                    var payback = Commercial.PaybackMonths(cfg, s, stats);
                    string back = payback == null ? string.Empty : $" · se paga em {Texts.Decimal(payback.Value, "0.0")} mês(es)";
                    string cost = cac == null ? "nenhum cliente ainda" : $"CAC {Texts.Money(cac.Value, false)}{back}";
                    main.Add(L($"Gasto {Texts.Money(stats.SpentTotalCents, false)} · {cost} · receita {Texts.Money(stats.RevenueTotalCents, false)}", "row-detail",
                        stats.RevenueTotalCents >= stats.SpentTotalCents ? "good" : "warn"));
                }
                else if (stats != null) main.Add(L($"Sem custo direto · receita {Texts.Money(stats.RevenueTotalCents, false)}", "row-detail", "good"));
                row.Add(main);
                _panelScroll.Add(row);
            }
        }

        private void BuildAds(Simulation sim, bool ready)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelScroll.Add(L("Verba de anúncios", "section-title"));
            var adSegments = Commercial.ChannelSegments(cfg, Commercial.Ads);
            _panelScroll.Add(L($"Atraem {SegmentList(adSegments)}. Cada real a mais rende menos. Cobrados por dia de uso, no fechamento do mês.", "row-detail"));
            double adConversion = Commercial.Conversion(cfg, s, adSegments).conversion;
            for (int i = 0; i < cfg.AdMonthlyBudgetsCents.Count; i++)
            {
                int level = i;
                long budget = cfg.AdMonthlyBudgetsCents[i];
                bool current = s.AdBudgetLevel == i;
                double clients = Commercial.AdLeadsPerDay(cfg, i) * adConversion * Commercial.DaysPerMonth;
                var row = E("row");
                var main = E("row-main");
                main.Add(L(i == 0 ? "Sem anúncios" : Texts.Money(budget, false) + "/mês", "row-title"));
                if (i > 0) main.Add(L(clients > 0 ? $"≈ {Texts.Decimal(clients, "0.0")} clientes/mês · CAC estimado {Texts.Money((long)(budget / clients), false)}" : "ninguém fecha com os planos à venda", "row-detail"));
                row.Add(main);
                var pick = B(current ? "Atual" : "Escolher", () => _ctl.Run(() => sim.Execute(new SetAdBudgetCommand(level))), "btn", "small");
                pick.EnableInClassList("selected", current);
                pick.SetEnabled(ready || i == 0);
                row.Add(pick);
                _panelScroll.Add(row);
            }

            _panelScroll.Add(L(Texts.Name(Commercial.Accountants), "section-title"));
            var partnerSegments = Commercial.ChannelSegments(cfg, Commercial.Accountants);
            double partners = cfg.AccountantPartnershipLeadsPerDay * Commercial.Conversion(cfg, s, partnerSegments).conversion * Commercial.DaysPerMonth;
            var partnerRow = E("row");
            var partnerMain = E("row-main");
            partnerMain.Add(L($"{Texts.Money(cfg.AccountantPartnershipMonthlyCents, false)}/mês", "row-title"));
            string partnerCac = partners > 0 ? $" · CAC estimado {Texts.Money((long)(cfg.AccountantPartnershipMonthlyCents / partners), false)}" : string.Empty;
            partnerMain.Add(L($"≈ {Texts.Decimal(partners, "0.0")} clientes/mês{partnerCac} · traz {SegmentList(partnerSegments)}", "row-detail"));
            partnerRow.Add(partnerMain);
            bool active = s.AccountantPartnership;
            var partner = B(active ? "Encerrar" : "Começar", () => _ctl.Run(() => sim.Execute(new SetAccountantPartnershipCommand(!active))), "btn", "small");
            if (!active) partner.AddToClassList("primary");
            partner.SetEnabled(active || ready);
            partnerRow.Add(partner);
            _panelScroll.Add(partnerRow);
        }

        private void BuildFairs(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelScroll.Add(L("Feiras do setor", "section-title"));
            _panelScroll.Add(L($"Data fixa no ano; inscrição paga até {cfg.FairRegistrationDeadlineDays} dias antes, sem devolução. Os contatos rendem a partir do dia da feira.", "row-detail"));
            foreach (var def in cfg.Fairs)
            {
                var fair = def;
                var row = E("row");
                var main = E("row-main");
                var next = Commercial.NextFairStart(cfg, fair, sim.Now);
                main.Add(L($"{Texts.Name(fair.Id)} · {Texts.Date(next)}", "row-title"));
                double clients = fair.LeadsPerDay * fair.LeadDays * Commercial.Conversion(cfg, s, fair.SegmentWeights).conversion;
                main.Add(L($"≈ {clients:0} clientes em {fair.LeadDays} dias · +{fair.ReputationGain} reputação · traz {SegmentList(fair.SegmentWeights)}", "row-detail"));
                row.Add(main);
                var registration = s.FairRegistrations.Find(r => r.FairId == fair.Id);
                if (registration != null)
                {
                    main.Add(L(sim.Now.TotalMinutes >= registration.StartsAtMinutes
                        ? $"Contatos rendendo até {Texts.Date(new GameTime(registration.EndsAtMinutes))}"
                        : $"Inscrição paga para {Texts.Date(new GameTime(registration.StartsAtMinutes))}", "row-detail", "good"));
                }
                else
                {
                    var join = B($"Inscrever ({Texts.Money(fair.CostCents, false)})", () => _ctl.Run(() => sim.Execute(new RegisterFairCommand(fair.Id))), "btn", "small", "primary");
                    join.SetEnabled(Commercial.FairBlockReason(cfg, s, fair, sim.Now) == null);
                    row.Add(join);
                }
                _panelScroll.Add(row);
            }
        }

        private static string PerMonth(double perDay) => Texts.Decimal(perDay * Commercial.DaysPerMonth, "0.0");

        /// <summary>Segmentos de uma mistura, do maior peso ao menor; vazio = o mercado todo.</summary>
        private static string SegmentList(List<SegmentWeight> weights) =>
            weights.Count == 0 ? "todos os segmentos"
                : string.Join(", ", weights.Where(w => w.Weight > 0).OrderByDescending(w => w.Weight).Select(w => Texts.Name(w.SegmentId)));

        private void BuildPeopleFront(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            BuildMorale(sim);
            _panelScroll.Add(L("Treinamento", "section-title"));
            _panelScroll.Add(L($"{Texts.Money(cfg.TrainingCostCents, false)} por curso: +{cfg.TrainingSkillGain} de habilidade. Um curso a cada {cfg.TrainingCooldownDays} dias por pessoa. O salário de mercado sobe junto.", "row-detail"));
            foreach (var emp in s.Employees.OrderBy(e => e.Skill))
            {
                var e = emp;
                var row = E("row");
                var main = E("row-main");
                main.Add(L(e.Name + (e.IsFounder ? " (fundador)" : string.Empty), "row-title"));
                bool ready = sim.CanTrainNow(e);
                string wait = ready ? string.Empty
                    : " · próximo curso em " + Texts.Days(e.LastTrainedAtMinutes + (long)cfg.TrainingCooldownDays * GameTime.MinutesPerDay - s.NowMinutes);
                main.Add(L($"Habilidade {e.Skill}{wait}", "row-detail"));
                row.Add(main);
                var train = B("Treinar", () => _ctl.Run(() => sim.Execute(new TrainEmployeeCommand(e.Id))), "btn", "small");
                train.SetEnabled(e.Skill < 100 && ready && CanAfford(sim, cfg.TrainingCostCents));
                row.Add(train);
                _panelScroll.Add(row);
            }
        }

        /// <summary>Moral de cada contratado com o motivo, reajuste salarial e benefícios.</summary>
        private void BuildMorale(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelScroll.Add(L("Moral", "section-title"));
            _panelScroll.Add(L($"A moral anda {cfg.MoraleChangePerDay:0} ponto por dia até o alvo. Em {cfg.MoraleBase:0} o rendimento é normal; vai de {Texts.Percent(cfg.MoraleMinProductivity)} em 0 a {Texts.Percent(cfg.MoraleMaxProductivity)} em 100. Abaixo de {cfg.MoraleRiskThreshold:0}, a pessoa pode pedir demissão.", "row-detail"));
            double load = Workload.Load(cfg, s, sim.Now);
            var hired = s.Employees.Where(e => !e.IsFounder).OrderBy(e => e.Morale).ToList();
            if (hired.Count > 0)
            {
                int climate = People.ClimateReputation(cfg, s);
                Kv("Moral média da equipe", $"{People.AverageMorale(s):0}", climate > 0 ? "good" : climate < 0 ? "bad" : null);
                _panelScroll.Add(L(hired.Count < cfg.ClimateMinTeam
                    ? $"Com {cfg.ClimateMinTeam} contratados ou mais, o clima passa a mexer na reputação."
                    : $"Clima: {(climate == 0 ? "sem efeito na" : Signed(climate) + " de")} reputação na virada do mês. Média de {cfg.ClimateGoodMorale:0} ou mais dá +{cfg.ClimateReputationPerMonth}; abaixo de {cfg.ClimateBadMorale:0} tira {cfg.ClimateReputationPerMonth}. Cada pedido de demissão custa {cfg.ReputationLossPerResignation} de reputação.", "row-detail"));
            }
            if (hired.Count == 0) _panelScroll.Add(L("Ninguém contratado ainda.", "row-detail"));
            foreach (var emp in hired)
            {
                var e = emp;
                var target = People.Morale(cfg, s, e, load);
                var row = E("row");
                var main = E("row-main");
                main.Add(L($"{e.Name} · {Texts.Role(e.Role)}", "row-title"));
                string cls = e.Morale < cfg.MoraleRiskThreshold ? "bad" : Math.Min(e.Morale, target.Target) < cfg.ClimateBadMorale ? "warn" : "good";
                main.Add(L($"Moral {e.Morale:0} → {target.Target:0}", "row-detail", cls));
                var why = new List<string> { $"base {target.Base:0}" };
                if (Math.Abs(target.Salary) >= 0.5) why.Add($"salário {Signed(target.Salary)}");
                if (target.Benefits > 0) why.Add($"benefícios {Signed(target.Benefits)}");
                if (target.Overload <= -0.5) why.Add($"sobrecarga {Signed(target.Overload)}");
                double risk = People.MonthlyResignChance(cfg, e);
                if (risk > 0) why.Add($"risco de sair {Texts.Percent(risk)}/mês");
                main.Add(L(string.Join(" · ", why), "row-detail"));
                row.Add(main);
                long raise = e.IsIntern ? 0 : People.MarketSalaryCents(cfg, e.Skill, e.Role) - e.MonthlySalaryCents;
                if (raise > 0)
                {
                    var adjust = B($"Reajustar (+{Texts.Money(raise, false)}/mês)", () => _ctl.Run(() => sim.Execute(new AdjustSalaryCommand(e.Id))), "btn", "small");
                    adjust.tooltip = "Leva o salário ao valor de mercado para a habilidade e o papel. Encargos à parte.";
                    row.Add(adjust);
                }
                _panelScroll.Add(row);
            }

            _panelScroll.Add(L("Benefícios", "section-title"));
            _panelScroll.Add(L($"Valem para todos os contratados e são cobrados por dia de uso, no fechamento do mês. Cortar um benefício tira {cfg.BenefitCutMoralePenalty:0} pontos de moral de cada um na hora.", "row-detail"));
            foreach (var benefit in cfg.Benefits)
            {
                var b = benefit;
                bool on = s.Benefits.Contains(b.Id);
                var row = E("row");
                var main = E("row-main");
                main.Add(L(Texts.Name(b.Id), "row-title"));
                string energy = b.EnergyDrainFactor < 1 ? $" · cansa {Texts.Percent(1 - b.EnergyDrainFactor)} menos" : string.Empty;
                main.Add(L($"+{b.MoraleBonus:0} de moral{energy} · {Texts.Money(b.MonthlyCostPerPersonCents, false)}/mês por pessoa", "row-detail"));
                main.Add(L($"{(on ? "Ativo" : "Custaria")}: {Texts.Money(b.MonthlyCostPerPersonCents * hired.Count, false)}/mês com a equipe atual", "row-detail", on ? "good" : null));
                row.Add(main);
                row.Add(on
                    ? B("Cortar", () => _ctl.Run(() => sim.Execute(new SetBenefitCommand(b.Id, false))), "btn", "small")
                    : B("Oferecer", () => _ctl.Run(() => sim.Execute(new SetBenefitCommand(b.Id, true))), "btn", "small", "primary"));
                _panelScroll.Add(row);
            }
        }

        private static string Signed(double value) => (value >= 0 ? "+" : "-") + Math.Abs(value).ToString("0");

        private void BuildGoals(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelTitle.text = "Metas";
            _panelSubtitle.text = "As metas da fase dão reputação e não bloqueiam nada. O investidor é opcional: traz dinheiro, leva parte do lucro e cobra resultado a cada trimestre.";

            if (Investors.IsActive(s)) BuildInvestorGoal(sim);
            for (int i = Math.Min(s.OfficeTier, cfg.Stages.Count - 1); i >= 0; i--) BuildStage(sim, i, open: true);
            if (s.OfficeTier + 1 < cfg.Stages.Count) BuildStage(sim, s.OfficeTier + 1, open: false);
            BuildInvestorOffers(sim);
        }

        private void BuildStage(Simulation sim, int index, bool open)
        {
            var s = sim.State;
            var cfg = sim.Config;
            var stage = cfg.Stages[index];
            int done = stage.Goals.Count(g => CompanyGoals.IsDone(s, g));
            string state = !open ? "próxima fase, conta depois da mudança" : done == stage.Goals.Count ? "completa" : $"{done} de {stage.Goals.Count}";
            _panelScroll.Add(L($"Fase {Texts.Name(stage.Id)} · {state}", "section-title"));
            // Fase já completa ocupa só o título.
            if (open && done == stage.Goals.Count) return;
            if (open) _panelScroll.Add(L($"Reputação +{cfg.ReputationPerGoal} por meta e +{cfg.ReputationPerStage} pela fase completa.", "row-detail"));
            foreach (var g in stage.Goals)
            {
                var goal = g;
                if (CompanyGoals.IsDone(s, goal))
                {
                    Kv(Texts.Name(goal.Id), "cumprida", "good");
                    continue;
                }
                KvLive(Texts.Name(goal.Id), () => (GoalProgress(goal, CompanyGoals.Current(cfg, s, goal.Metric)), null));
                if (!open) continue;
                var bar = Bar(out var fill);
                void Refresh() => SetBar(fill, CompanyGoals.Current(cfg, s, goal.Metric) / goal.Target, "progress");
                Refresh();
                _refreshers.Add(Refresh);
                _panelScroll.Add(bar);
            }
        }

        private static string GoalProgress(GoalDefinition goal, double current)
        {
            switch (goal.Metric)
            {
                case GoalMetric.ProductLaunched: return "em desenvolvimento";
                case GoalMetric.MonthlyRevenueCents: return $"{Texts.Money((long)current, false)} de {Texts.Money((long)goal.Target, false)}";
                default: return $"{Math.Floor(current):0} de {goal.Target:0}";
            }
        }

        private void BuildInvestorGoal(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            var inv = s.Investor;
            _panelScroll.Add(L($"Meta do investidor até {Texts.Date(new GameTime(inv.GoalEndsAtMinutes))}", "section-title"));
            if (inv.Austerity)
            {
                _panelScroll.Add(L("Plano de cortes: sem contratar nem anunciar neste trimestre. Basta fechar o trimestre sem prejuízo projetado.", "row-detail", "warn"));
                KvLive("Resultado mensal projetado", () =>
                {
                    long result = Investors.ProjectedMonthlyResultCents(cfg, s);
                    return (Texts.Money(result, false), result >= 0 ? "good" : "bad");
                });
            }
            else
            {
                KvLive("Receita recorrente", () => ($"{Texts.Money(Investors.MonthlyRevenueCents(s), false)} de {Texts.Money(inv.GoalRevenueCents, false)}", Investors.RevenueGoalMet(s) ? "good" : "warn"));
                var bar = Bar(out var fill);
                void Refresh() => SetBar(fill, Investors.MonthlyRevenueCents(s) / (double)Math.Max(1, inv.GoalRevenueCents), "progress");
                Refresh();
                _refreshers.Add(Refresh);
                _panelScroll.Add(bar);
                KvLive("Satisfação média", () => ($"{Math.Floor(Investors.AverageSatisfaction(s)):0} (mínimo {cfg.InvestorMinSatisfaction:0})", Investors.SatisfactionGoalMet(cfg, s) ? "good" : "warn"));
            }
            KvLive("Prazo", () => (Texts.Days(Math.Max(0, inv.GoalEndsAtMinutes - s.NowMinutes)), null));

            int left = cfg.InvestorMissesToOust - inv.Pressure;
            Kv("Pressão", inv.Pressure == 0 ? "nenhuma" : $"{inv.Pressure} de {cfg.InvestorMissesToOust}", inv.Pressure == 0 ? "good" : left == 1 ? "bad" : "warn");
            _panelScroll.Add(L(left == 1
                ? "Se a próxima meta falhar, você perde o comando e o jogo acaba. Cumprir a meta cheia zera a pressão; o plano de cortes baixa um degrau."
                : $"Metas descumpridas em seguida: 1 = aviso, {cfg.InvestorMissesToOust - 1} = exigência, {cfg.InvestorMissesToOust} = você perde o comando. Faltam {left}.", "row-detail", left == 1 ? "bad" : "muted"));

            if (Investors.AwaitsResponse(s))
            {
                KvLive("Prazo para responder", () => (Texts.Days(Math.Max(0, inv.ResponseUntilMinutes - s.NowMinutes)), "bad"));
                _panelScroll.Add(L("Plano de cortes: sem contratar nem anunciar até o fim do trimestre, e basta não ter prejuízo. Meta cheia: sem restrições, com a cobrança de sempre. Sem resposta, vale a meta cheia.", "row-detail"));
                _panelScroll.Add(B("Plano de cortes", () => _ctl.Run(() => sim.Execute(new RespondToInvestorCommand(true))), "btn", "menu-btn", "primary"));
                _panelScroll.Add(B("Manter a meta cheia", () => _ctl.Run(() => sim.Execute(new RespondToInvestorCommand(false))), "btn", "menu-btn"));
            }
        }

        private void BuildInvestorOffers(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            var inv = s.Investor;
            if (Investors.IsActive(s))
            {
                _panelScroll.Add(L("Participação do investidor", "section-title"));
                Kv("Fatia da empresa", Texts.Percent(inv.Equity));
                Kv("Investido", Texts.Money(inv.InvestedCents, false));
                KvLive("Lucro já distribuído", () => (Texts.Money(inv.DistributedCents, false), null));
                KvLive("Preço da recompra", () => (Texts.Money(Investors.BuybackCents(cfg, s), false), null));
                _panelScroll.Add(L($"A recompra custa a fatia × {cfg.InvestorValuationMultiple:0} meses de receita, no mínimo {Texts.Percent(cfg.InvestorMinBuybackMultiple)} do investido. Acabam as metas e a divisão do lucro.", "row-detail"));
                InvestorButton("recompra", "Recomprar tudo", CanAfford(sim, Investors.BuybackCents(cfg, s)), () => sim.Execute(new BuyOutInvestorCommand()), _panelScroll);
            }

            _panelScroll.Add(L("Rodadas de investimento", "section-title"));
            foreach (var round in cfg.InvestorRounds)
            {
                var rd = round;
                string block = Investors.BlockReason(s, rd);
                var row = E("row");
                var main = E("row-main");
                main.Add(L($"{Texts.Name(rd.Id)} · {Texts.Percent(rd.Equity)} da empresa", "row-title"));
                if (block == "investor.round_taken") main.Add(L("Já usada nesta partida.", "row-detail"));
                else
                {
                    var offer = L(string.Empty, "row-detail");
                    void Refresh() => offer.text = $"{Texts.Money(Investors.OfferCents(rd, s), false)} em caixa hoje · leva {Texts.Percent(rd.Equity)} do lucro mensal e cobra crescimento de até {Texts.Percent(rd.QuarterlyGrowth)} por trimestre (menos quanto maior a empresa) com satisfação de {cfg.InvestorMinSatisfaction:0}";
                    Refresh();
                    _refreshers.Add(Refresh);
                    main.Add(offer);
                    var needs = new List<string> { $"{rd.RequiredClients} clientes" };
                    if (rd.RequiredRevenueCents > 0) needs.Add($"{Texts.Money(rd.RequiredRevenueCents, false)} de receita mensal");
                    if (rd.RequiredReputation > 0) needs.Add($"reputação {rd.RequiredReputation}");
                    if (block != null) main.Add(L(block == "investor.under_pressure" ? "Indisponível com metas descumpridas." : "Exige produto lançado, " + string.Join(", ", needs) + ".", "row-detail", "warn"));
                }
                row.Add(main);
                if (block == null) InvestorButton(rd.Id, "Aceitar", true, () => sim.Execute(new AcceptInvestmentCommand(rd.Id)), row);
                _panelScroll.Add(row);
            }
        }

        /// <summary>Ação irreversível: o primeiro clique pede confirmação.</summary>
        private void InvestorButton(string id, string text, bool enabled, Func<CommandResult> command, VisualElement parent)
        {
            bool pending = _pendingInvestor == id;
            var button = B(pending ? "Confirmar" : text, () =>
            {
                if (!pending)
                {
                    _pendingInvestor = id;
                    _nextTick = 0f;
                    return;
                }
                _pendingInvestor = null;
                _ctl.Run(command);
                _nextTick = 0f;
            }, "btn", "small", pending ? "danger" : "primary");
            button.SetEnabled(enabled);
            parent.Add(button);
        }

        private void BuildFinance(Simulation sim)
        {
            var s = sim.State;
            var cfg = sim.Config;
            _panelTitle.text = "Finanças";
            _panelSubtitle.text = $"Fechamento no 1º dia de cada mês. Imposto simplificado: {Texts.Percent(cfg.RevenueTaxRate)} sobre a receita (Simples Nacional, Anexo III, 1ª faixa). Três meses seguidos no vermelho com caixa negativo levam à falência.";
            var tier = cfg.OfficeTiers[Mathf.Clamp(s.OfficeTier, 0, cfg.OfficeTiers.Count - 1)];
            long payroll = 0;
            foreach (var e in s.Employees) payroll += FinanceSystem.MonthlyCost(cfg, e).Cents;

            _panelScroll.Add(L("Projeção do mês", "section-title"));
            KvLive("Caixa", () => (Texts.Money(s.CashCents), s.CashCents < 0 ? "bad" : null));
            KvLive("Receita recorrente", () => (Texts.Money(Mrr(s)), null));
            KvLive("Impostos estimados", () => ("-" + Texts.Money((long)Math.Round(Mrr(s) * cfg.RevenueTaxRate)), null));
            Kv("Aluguel", "-" + Texts.Money(tier.MonthlyRentCents));
            Kv("Infraestrutura", "-" + Texts.Money(InfrastructureSystem.Level(cfg, s).MonthlyCostCents));
            Kv("Folha (salários, encargos, estrutura)", "-" + Texts.Money(payroll));
            long benefits = People.MonthlyBenefitsCents(cfg, s);
            if (benefits > 0) Kv("Benefícios", "-" + Texts.Money(benefits));
            long tools = Operations.Effects(cfg, s).MonthlyCostCents;
            if (tools > 0) Kv("Ferramentas dos projetos", "-" + Texts.Money(tools));
            long marketing = Commercial.MonthlyMarketingCents(cfg, s);
            if (marketing > 0) Kv("Anúncios e parceria", "-" + Texts.Money(marketing));
            if (s.MarketingAccruedCents > 0) KvLive("Anúncios e parceria já usados (a pagar)", () => (Texts.Money(s.MarketingAccruedCents), null));
            if (s.LoanInstallmentsLeft > 0) Kv("Parcela do empréstimo", "-" + Texts.Money(s.LoanInstallmentCents));
            KvLive("Resultado projetado", () =>
            {
                long r = Investors.ProjectedMonthlyResultCents(cfg, s);
                return (Texts.Money(r), r < 0 ? "bad" : "good");
            });
            if (Investors.IsActive(s))
                KvLive($"Parte do investidor ({Texts.Percent(s.Investor.Equity)} do lucro)", () =>
                    (Texts.Money(-Investors.DistributionCents(s, Investors.ProjectedMonthlyResultCents(cfg, s), s.CashCents)), null));
            KvLive("Fôlego de caixa", () =>
            {
                long r = Investors.ProjectedMonthlyResultCents(cfg, s);
                if (r >= 0) return ("o mês se paga", "good");
                return s.CashCents > 0 ? ($"{s.CashCents / Math.Max(1, -r)} mês(es)", "warn") : ("sem caixa", "bad");
            });

            _panelScroll.Add(L("Empréstimo (capital de giro)", "section-title"));
            if (s.LoanInstallmentsLeft > 0)
            {
                Kv("Saldo devedor", Texts.Money(s.LoanBalanceCents));
                Kv("Parcelas restantes", $"{s.LoanInstallmentsLeft}× de {Texts.Money(s.LoanInstallmentCents, false)}");
                var payoff = B($"Quitar agora ({Texts.Money(s.LoanBalanceCents, false)})", () => _ctl.Run(() => sim.Execute(new PayOffLoanCommand())), "btn", "menu-btn");
                payoff.SetEnabled(CanAfford(sim, s.LoanBalanceCents));
                _panelScroll.Add(payoff);
            }
            else
            {
                long limit = FinanceSystem.LoanLimitCents(cfg, s);
                _panelScroll.Add(L($"Juros de {Texts.Percent(cfg.LoanMonthlyInterestRate)} ao mês, {cfg.LoanInstallments} parcelas fixas (Price) descontadas no fechamento. O limite cresce com a receita recorrente: {Texts.Money(cfg.LoanBaseLimitCents, false)} + {cfg.LoanLimitPerMonthlyRevenue:0}× a receita do mês, até {Texts.Money(cfg.LoanMaxLimitCents, false)}.", "row-detail"));
                Kv("Limite disponível", Texts.Money(limit, false));
                foreach (long amount in LoanOptions(cfg, limit))
                {
                    long a = amount;
                    var row = E("row");
                    var main = E("row-main");
                    main.Add(L(Texts.Money(a, false), "row-title"));
                    long installment = FinanceSystem.LoanInstallmentCents(cfg, a);
                    main.Add(L($"{cfg.LoanInstallments}× de {Texts.Money(installment, false)} · total {Texts.Money(installment * cfg.LoanInstallments, false)}", "row-detail"));
                    row.Add(main);
                    row.Add(B("Pegar", () => _ctl.Run(() => sim.Execute(new TakeLoanCommand(a))), "btn", "small", "primary"));
                    _panelScroll.Add(row);
                }
            }

            _panelScroll.Add(L("Fechamentos desta sessão", "section-title"));
            if (_ctl.MonthHistory.Count == 0) _panelScroll.Add(L("Nenhum mês fechado desde que o jogo foi aberto.", "row-detail"));
            foreach (var m in _ctl.MonthHistory.Reverse().Take(24))
            {
                long net = m.Revenue.Cents - m.Expenses.Cents;
                Kv($"{Texts.MonthYear(m.Year, m.Month)}: receita {Texts.Money(m.Revenue, false)} · despesas {Texts.Money(m.Expenses, false)}", Texts.Money(net, false), net < 0 ? "bad" : "good");
            }
        }

        // ---------- menus em sobreposição ----------

        public void ShowMainMenu(bool canContinue, string versionLine)
        {
            CloseOverlay();
            SetHudVisible(false);
            var overlay = E("overlay");
            var card = E("menu-card");
            overlay.Add(card);
            card.Add(L("Fiscal Tycoon", "menu-title"));
            card.Add(L("Monte uma software house de NF-e, conquiste clientes e sobreviva às Notas Técnicas da SEFAZ.", "menu-subtitle"));
            card.Add(L("Nome da empresa", "field-label"));
            var company = new TextField { value = "Nuvem Fiscal Sistemas", maxLength = 40 };
            company.AddToClassList("text-field");
            card.Add(company);
            card.Add(L("Nome do fundador", "field-label"));
            var founder = new TextField { value = "Você", maxLength = 30 };
            founder.AddToClassList("text-field");
            card.Add(founder);
            var spacer = E();
            spacer.style.height = 10;
            card.Add(spacer);
            card.Add(B("Nova campanha", () => _ctl.NewGame(company.value, founder.value), "btn", "primary", "menu-btn"));
            var cont = B("Continuar", () => _ctl.ContinueGame(), "btn", "menu-btn");
            cont.SetEnabled(canContinue);
            card.Add(cont);
            card.Add(B("Sair", () => _ctl.QuitGame(), "btn", "menu-btn"));
            card.Add(L("Controles: WASD ou setas movem a câmera · Q/E giram · roda do mouse aproxima · botão do meio arrasta · clique num funcionário para ver o que ele faz · Espaço pausa · 1, 2, 3 mudam a velocidade · Esc abre o menu.", "menu-footer"));
            card.Add(L(versionLine, "menu-footer"));
            _overlayHost.Add(overlay);
        }

        public void ShowPauseMenu(bool canLoad)
        {
            CloseOverlay();
            var overlay = E("overlay");
            var card = E("menu-card");
            overlay.Add(card);
            card.Add(L("Pausado", "menu-title"));
            card.Add(B("Continuar", () => _ctl.TogglePauseMenu(), "btn", "primary", "menu-btn"));
            card.Add(B("Salvar", () => _ctl.SaveGame(), "btn", "menu-btn"));
            var load = B("Carregar último save", () => _ctl.ContinueGame(), "btn", "menu-btn");
            load.SetEnabled(canLoad);
            card.Add(load);
            card.Add(B("Salvar e voltar ao menu", () => _ctl.ReturnToMenu(save: true), "btn", "menu-btn"));
            card.Add(B("Salvar e sair", () => _ctl.QuitGame(), "btn", "danger", "menu-btn"));
            card.Add(L("O jogo também salva sozinho a cada fechamento de mês.", "menu-footer"));
            _overlayHost.Add(overlay);
        }

        public void ShowGameOver(GameState s, bool canLoad)
        {
            CloseOverlay();
            var overlay = E("overlay");
            var card = E("menu-card");
            overlay.Add(card);
            card.Add(L(s.IsFounderOusted ? "Comando perdido" : "Falência", "menu-title"));
            if (s.IsFounderOusted)
                card.Add(L($"Depois de {s.Investor.Pressure} metas trimestrais descumpridas, o investidor trocou a diretoria.", "menu-subtitle"));
            card.Add(L($"{s.CompanyName} {(s.IsFounderOusted ? "segue sem você desde" : "encerrou as atividades em")} {Texts.Date(new GameTime(s.NowMinutes))}, com {s.Clients.Count} clientes e {s.Employees.Count} pessoas na equipe.", "menu-subtitle"));
            var load = B("Carregar último save", () => _ctl.ContinueGame(), "btn", "primary", "menu-btn");
            load.SetEnabled(canLoad);
            card.Add(load);
            card.Add(B("Voltar ao menu", () => _ctl.ReturnToMenu(save: false), "btn", "menu-btn"));
            _overlayHost.Add(overlay);
        }

        public void CloseOverlay() => _overlayHost.Clear();

        // ---------- utilitários de dados ----------

        private static IEnumerable<TaskState> OpenTasks(GameState s) =>
            s.Tasks.Where(t => t.Status != TaskStatus.Done)
                .OrderByDescending(t => t.Priority)
                .ThenBy(t => t.Kind == TaskKind.Regulatory ? 0 : 1)
                .ThenBy(t => t.CreatedAtMinutes)
                .ThenBy(t => t.Id);

        private static string TaskTitle(GameState s, TaskState t)
        {
            string name = Texts.Name(t.DefinitionId);
            if (t.ClientId != 0)
            {
                var c = s.Clients.Find(x => x.Id == t.ClientId);
                if (c != null) name += " · " + c.Name;
            }
            return name;
        }

        private static TaskState FindTask(GameState s, int id)
        {
            if (id == 0) return null;
            foreach (var t in s.Tasks) if (t.Id == id) return t;
            return null;
        }

        private static long Mrr(GameState s)
        {
            long total = 0;
            foreach (var c in s.Clients) total += c.MonthlyFeeCents;
            return total;
        }

        private static double AverageSatisfaction(GameState s)
        {
            if (s.Clients.Count == 0) return 0;
            double sum = 0;
            foreach (var c in s.Clients) sum += c.Satisfaction;
            return sum / s.Clients.Count;
        }

        private static OfficeTierDefinition NextTier(Simulation sim)
        {
            int next = sim.State.OfficeTier + 1;
            return next < sim.Config.OfficeTiers.Count ? sim.Config.OfficeTiers[next] : null;
        }

        private static bool CanAfford(Simulation sim, long cents) => sim.State.CashCents >= cents;

        private static bool CanOutsource(Simulation sim, TaskState task) =>
            task.OutsourcedUntilMinutes == 0 && !task.MakesProductMarketReady && task.Status != TaskStatus.Done
            && sim.OutsourcedCount < sim.Config.FreelanceMaxConcurrent
            && CanAfford(sim, Simulation.FreelanceQuote(sim.Config, task).costCents);

        /// <summary>Valores oferecidos: um quarto, metade e o limite inteiro, em milhares, sem repetir e acima do mínimo.</summary>
        private static IEnumerable<long> LoanOptions(SimulationConfig cfg, long limit)
        {
            var seen = new HashSet<long>();
            foreach (long raw in new[] { limit / 4, limit / 2, limit })
            {
                long amount = raw / 100_000 * 100_000;
                if (amount >= cfg.LoanMinAmountCents && seen.Add(amount)) yield return amount;
            }
        }

        /// <summary>Texto e cor da carga da equipe (demanda semanal ÷ capacidade).</summary>
        private static (string text, string cls) LoadText(Simulation sim)
        {
            var s = sim.State;
            if (!s.Product.IsMarketReady) return ("-", null);
            double load = Workload.Load(sim.Config, s, sim.Now);
            if (double.IsInfinity(load)) return ("sem dev", "bad");
            return (Texts.Percent(load), load >= 1.0 ? "bad" : load >= 0.8 ? "warn" : "good");
        }

        // ---------- utilitários de UI ----------

        private void AddNav(VisualElement nav, HudPanel panel, string text)
        {
            var b = B(text, () => Open(panel), "nav-btn");
            _navButtons[panel] = b;
            nav.Add(b);
        }

        private static Label Stat(VisualElement parent, string label)
        {
            var box = E("stat");
            box.Add(L(label, "stat-label"));
            var value = L("-", "stat-value");
            box.Add(value);
            parent.Add(box);
            return value;
        }

        private Label Kv(string key, string value, string valueClass = null)
        {
            var row = E("kv");
            var k = L(key, "kv-key");
            k.style.flexShrink = 1;
            k.style.whiteSpace = WhiteSpace.Normal;
            row.Add(k);
            var v = L(value, "kv-value");
            if (valueClass != null) v.AddToClassList(valueClass);
            row.Add(v);
            _panelScroll.Add(row);
            return v;
        }

        /// <summary>Atualizador de um valor chave-valor: texto e cor (warn/bad/good) recalculados a cada tique.</summary>
        private void KvLive(string key, Func<(string text, string cls)> value)
        {
            var label = Kv(key, string.Empty);
            void Refresh()
            {
                var (text, cls) = value();
                label.text = text;
                label.EnableInClassList("good", cls == "good");
                label.EnableInClassList("warn", cls == "warn");
                label.EnableInClassList("bad", cls == "bad");
            }
            Refresh();
            _refreshers.Add(Refresh);
        }

        private static Label Chip(TaskKind kind)
        {
            string cls = kind == TaskKind.Bug ? "bug" : kind == TaskKind.Regulatory ? "fiscal" : kind == TaskKind.Support ? "support" : "feature";
            return L(Texts.Kind(kind), "chip", cls);
        }

        private static VisualElement Bar(out VisualElement fill)
        {
            var bar = E("bar");
            fill = E("bar-fill");
            bar.Add(fill);
            return bar;
        }

        private static void SetBar(VisualElement fill, double fraction, string forcedClass = null)
        {
            double f = Math.Max(0, Math.Min(1, double.IsNaN(fraction) ? 0 : fraction));
            fill.style.width = Length.Percent((float)(f * 100));
            if (forcedClass != null)
            {
                fill.EnableInClassList("warn", forcedClass == "warn");
                fill.EnableInClassList("bad", forcedClass == "bad");
            }
            else
            {
                fill.EnableInClassList("bad", f < 0.3);
                fill.EnableInClassList("warn", f >= 0.3 && f < 0.6);
            }
        }

        private static VisualElement E(params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            return e;
        }

        private static Label L(string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (var c in classes) l.AddToClassList(c);
            return l;
        }

        private static Button B(string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text };
            foreach (var c in classes) b.AddToClassList(c);
            return b;
        }
    }
}
