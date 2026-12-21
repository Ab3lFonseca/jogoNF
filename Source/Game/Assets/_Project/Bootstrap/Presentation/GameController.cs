using System;
using System.Collections.Generic;
using Game.Core;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Game.Bootstrap.Presentation
{
    /// <summary>
    /// Laço do jogo jogável: relógio (pausa/1×/2×/4×), mundo 3D, HUD, menus, salvamento.
    /// A simulação continua sendo a única fonte de verdade; esta classe só a avança e a desenha.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        public const string Slot = "slot1";

        /// <summary>Minutos de jogo por segundo real: pausa, 1×, 2×, 4×.</summary>
        private static readonly int[] SpeedMinutesPerSecond = { 0, 60, 240, 960 };
        /// <summary>Noites e fins de semana passam mais rápido: não há o que ver.</summary>
        private const int OffHoursMultiplier = 6;
        /// <summary>Teto por quadro, contra espiral após um travamento longo (ex.: janela arrastada).</summary>
        private const long MaxMinutesPerFrame = 6 * 60;

        private GameSession _session;
        private BuildInfo _build;
        private GameHud _hud;
        private CameraRig _rig;
        private EmployeeDirector _employees;
        private Transform _officeRoot;
        private OfficeLayout _layout;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<MonthClosed> _monthHistory = new List<MonthClosed>();
        private int _speedIndex = 1;
        private int _speedBeforePause = 1;
        private double _minuteAccumulator;
        private bool _pauseMenuOpen;
        private bool _gameOverShown;
        private bool _autosavePending;
        private bool _officeDirty;

        public Simulation Simulation => _session?.Simulation;
        public int SpeedIndex => _speedIndex;
        public IReadOnlyList<MonthClosed> MonthHistory => _monthHistory;
        public GameHud Hud => _hud;
        public OfficeLayout Layout => _layout;
        public EmployeeDirector Employees => _employees;
        public bool HasSave => _session != null && _session.HasSave(Slot);
        /// <summary>Teste automatizado: desliga autosave e salvamento ao sair (usa slot próprio).</summary>
        public string SlotName { get; set; } = Slot;

        public void Init(BuildInfo build)
        {
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _session = new GameSession(GameSession.DefaultSaveDirectory, build.version, new UnitySimulationLogger());

            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("UI/GamePanelSettings")
                ?? throw new InvalidOperationException("PanelSettings ausente: Resources/UI/GamePanelSettings");
            _hud = new GameHud(this, doc.rootVisualElement);

            var world = new GameObject("World").transform;
            _officeRoot = new GameObject("Office").transform;
            _officeRoot.SetParent(world, false);
            _employees = new GameObject("Employees").AddComponent<EmployeeDirector>();
            _employees.transform.SetParent(world, false);
            _rig = new GameObject("CameraRig").AddComponent<CameraRig>();
            _rig.Init();
            _rig.IsPointerOverUi = () => _hud.IsPointerOverUi() || _hud.IsOverlayOpen;
            SetupLighting();

            ShowMainMenu();
        }

        // ---------- ações do jogador ----------

        public void NewGame(string company, string founder)
        {
            company = string.IsNullOrWhiteSpace(company) ? "Minha Software House" : company.Trim();
            founder = string.IsNullOrWhiteSpace(founder) ? "Fundador" : founder.Trim();
            if (!Attempt(() => _session.NewCampaign((ulong)DateTime.UtcNow.Ticks, company, founder), "Nova campanha")) return;
            _monthHistory.Clear();
            BindSimulation();
            _hud.Toast("Bem-vindo! Termine o MVP do emissor no Backlog para começar a vender.", "good");
        }

        public void ContinueGame()
        {
            if (!HasSaveInSlot()) { _hud.Toast("Nenhum jogo salvo encontrado.", "bad"); return; }
            if (!Attempt(() => _session.Load(SlotName), "Carregar")) return;
            _monthHistory.Clear();
            BindSimulation();
            _hud.Toast("Jogo carregado.", "good");
        }

        public void SaveGame()
        {
            if (Simulation == null || Simulation.IsGameOver) return;
            if (Attempt(() => _session.Save(SlotName), "Salvar")) _hud.Toast("Jogo salvo.", "good");
        }

        public void ReturnToMenu(bool save)
        {
            if (save && Simulation != null && !Simulation.IsGameOver) Attempt(() => _session.Save(SlotName), "Salvar");
            Unsubscribe();
            _session = new GameSession(GameSession.DefaultSaveDirectory, _build.version, new UnitySimulationLogger());
            ShowMainMenu();
        }

        public void QuitGame()
        {
            if (Simulation != null && !Simulation.IsGameOver) Attempt(() => _session.Save(SlotName), "Salvar");
            Debug.Log("[Game] Encerrando pelo menu.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(0);
#endif
        }

        public void SetSpeed(int index)
        {
            _speedIndex = Mathf.Clamp(index, 0, SpeedMinutesPerSecond.Length - 1);
            if (_speedIndex > 0) _speedBeforePause = _speedIndex;
        }

        public void TogglePauseMenu()
        {
            if (Simulation == null || _gameOverShown) return;
            _pauseMenuOpen = !_pauseMenuOpen;
            if (_pauseMenuOpen)
            {
                _speedBeforePause = _speedIndex > 0 ? _speedIndex : _speedBeforePause;
                _speedIndex = 0;
                _hud.ShowPauseMenu(HasSaveInSlot());
            }
            else
            {
                _hud.CloseOverlay();
                _speedIndex = _speedBeforePause;
            }
        }

        /// <summary>Executa um comando da simulação e mostra o erro ao jogador, se houver.</summary>
        public bool Run(Func<CommandResult> command)
        {
            CommandResult result;
            try
            {
                result = command();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Game] Comando falhou: {ex}");
                _hud.Toast("Erro inesperado: " + ex.Message, "bad");
                return false;
            }
            if (!result.Success) _hud.Toast(ErrorMessage(result.ErrorCode), "bad");
            return result.Success;
        }

        public void Select(EmployeeAvatar avatar) => _hud.Select(avatar);

        // ---------- laço ----------

        private void Update()
        {
            HandleKeys();
            AdvanceClock();
            if (_officeDirty) RebuildOffice();
            if (_autosavePending)
            {
                _autosavePending = false;
                if (SlotName == Slot && Simulation != null && !Simulation.IsGameOver) Attempt(() => _session.Save(SlotName), "Salvamento automático");
            }
            if (Simulation != null && Simulation.IsGameOver && !_gameOverShown)
            {
                _gameOverShown = true;
                _speedIndex = 0;
                _hud.ShowGameOver(Simulation.State, HasSaveInSlot());
            }
            HandleClick();
            UpdateWhiteboard();
            _hud.Tick();
        }

        private void OnApplicationQuit()
        {
            if (SlotName == Slot && Simulation != null && !Simulation.IsGameOver)
            {
                try { _session.Save(SlotName); }
                catch (Exception ex) { Debug.LogError($"[Game] Falha ao salvar na saída: {ex}"); }
            }
        }

        private void OnDestroy() => Unsubscribe();

        private void HandleKeys()
        {
            if (Simulation == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_gameOverShown) return;
                if (!_pauseMenuOpen && _hud.OpenPanel != HudPanel.None) _hud.Open(HudPanel.None);
                else TogglePauseMenu();
            }
            if (_pauseMenuOpen || _gameOverShown) return;
            if (Input.GetKeyDown(KeyCode.Space)) SetSpeed(_speedIndex == 0 ? _speedBeforePause : 0);
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SetSpeed(1);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SetSpeed(2);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SetSpeed(3);
            if (Input.GetKeyDown(KeyCode.F5)) SaveGame();
        }

        private void AdvanceClock()
        {
            var sim = Simulation;
            if (sim == null || sim.IsGameOver || _speedIndex == 0) return;
            var now = sim.Now;
            bool offHours = now.IsWeekend || now.Hour < sim.Config.WorkStartHour || now.Hour >= sim.Config.WorkEndHour;
            _minuteAccumulator += SpeedMinutesPerSecond[_speedIndex] * (offHours ? OffHoursMultiplier : 1) * Time.unscaledDeltaTime;
            long minutes = Math.Min((long)_minuteAccumulator, MaxMinutesPerFrame);
            if (minutes <= 0) return;
            _minuteAccumulator = Math.Min(_minuteAccumulator - minutes, 1.0);
            try
            {
                sim.Advance(minutes);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Game] Falha na simulação: {ex}");
                _speedIndex = 0;
                _hud.Toast("Erro na simulação; o jogo foi pausado. Detalhes no Player.log.", "bad");
            }
        }

        private void HandleClick()
        {
            if (Simulation == null || _pauseMenuOpen || _gameOverShown || !Input.GetMouseButtonDown(0)) return;
            if (_hud.IsPointerOverUi()) return;
            _hud.Select(_rig.TryPick(Input.mousePosition, out EmployeeAvatar avatar) ? avatar : null);
        }

        private void UpdateWhiteboard()
        {
            if (_layout?.Whiteboard == null || Simulation == null) return;
            var s = Simulation.State;
            TechnicalNoteState next = null;
            foreach (var n in s.TechnicalNotes)
            {
                if (n.Status != TechnicalNoteStatus.Pending && n.Status != TechnicalNoteStatus.Overdue) continue;
                if (next == null || n.EffectiveAtMinutes < next.EffectiveAtMinutes) next = n;
            }
            string text;
            if (next == null)
                text = s.Product.IsMarketReady ? $"Emissor v{s.Product.Version}\nSem NT pendente :)" : "META: lançar o MVP\ndo emissor de NF-e!";
            else
                text = $"NT {next.Code}\nVigência {Texts.Date(new GameTime(next.EffectiveAtMinutes))}" + (next.Status == TechnicalNoteStatus.Overdue ? "\nVENCIDA!" : string.Empty);
            if (_layout.Whiteboard.text != text) _layout.Whiteboard.text = text;
        }

        // ---------- ligação com a simulação ----------

        private void BindSimulation()
        {
            Unsubscribe();
            var sim = Simulation;
            _pauseMenuOpen = false;
            _gameOverShown = false;
            _speedIndex = 1;
            _speedBeforePause = 1;
            _minuteAccumulator = 0;

            var bus = sim.Events;
            _subscriptions.Add(bus.Subscribe<ClientSigned>(e => _hud.Toast($"Novo cliente ({Texts.Name(e.SegmentId)}, plano {Texts.Name(e.PlanId)}): {Texts.Money(e.MonthlyFee, false)}/mês", "good", "client.signed")));
            _subscriptions.Add(bus.Subscribe<ClientChurned>(e => _hud.Toast($"{e.ClientName} cancelou (satisfação {e.Satisfaction:0})", "bad", "client.churned")));
            _subscriptions.Add(bus.Subscribe<TechnicalNotePublished>(e => _hud.Toast($"SEFAZ publicou a NT {e.Code}: vigência em {Texts.Date(e.EffectiveAt)}. Já está no Backlog.", "fiscal")));
            _subscriptions.Add(bus.Subscribe<TechnicalNoteDelivered>(e => _hud.Toast($"NT {e.Code} entregue{(e.Late ? " com atraso" : " no prazo")}.", e.Late ? "fiscal" : "good")));
            _subscriptions.Add(bus.Subscribe<TechnicalNoteMissed>(e => _hud.Toast($"NT {e.Code} entrou em vigência sem entrega: notas dos clientes sendo rejeitadas!", "bad")));
            _subscriptions.Add(bus.Subscribe<FeatureReleased>(e => _hud.Toast(e.FeatureId.StartsWith("linha.")
                ? $"Nova linha no mercado: {Texts.Name(e.FeatureId)}. Clientes já podem contratar o módulo."
                : $"Lançado: {Texts.Name(e.FeatureId)} (v{e.ProductVersion})", "good")));
            _subscriptions.Add(bus.Subscribe<ProductLineStarted>(e => _hud.Toast($"Desenvolvimento de {Texts.Name(e.LineId)} começou ({Texts.Money(e.Cost, false)}). Já está no Backlog.", null)));
            _subscriptions.Add(bus.Subscribe<FairRegistered>(e => _hud.Toast($"Inscrição paga: {Texts.Name(e.FairId)} em {Texts.Date(e.StartsAt)}.", "good")));
            _subscriptions.Add(bus.Subscribe<FairOpened>(e => _hud.Toast($"{Texts.Name(e.FairId)} abriu: +{e.ReputationGain} de reputação e contatos até {Texts.Date(e.LeadsUntil)}.", "good")));
            _subscriptions.Add(bus.Subscribe<FairEnded>(e => _hud.Toast($"Os contatos da {Texts.Name(e.FairId)} acabaram. Veja o resultado em Investir → Comercial.", null)));
            _subscriptions.Add(bus.Subscribe<EmployeeTrained>(e => _hud.Toast($"{e.Name} concluiu o treinamento (habilidade {e.NewSkill}).", "good")));
            _subscriptions.Add(bus.Subscribe<InfraUpgraded>(e => _hud.Toast($"Infraestrutura migrada para {Texts.Name(e.LevelId)}.", "good")));
            _subscriptions.Add(bus.Subscribe<InfraIncident>(e => _hud.Toast($"Queda no servidor: {e.Clients} clientes para capacidade de {e.Capacity}. Melhore a infraestrutura!", "bad", "infra.incident")));
            _subscriptions.Add(bus.Subscribe<ProductBecameMarketReady>(e => _hud.Toast("O emissor está no mercado! Os primeiros clientes já podem assinar.", "good")));
            _subscriptions.Add(bus.Subscribe<EmployeeHired>(e => _hud.Toast($"{e.Name} entrou para a equipe (habilidade {e.Skill}).", "good")));
            _subscriptions.Add(bus.Subscribe<EmployeeAtRisk>(e => _hud.Toast($"{e.Name} está insatisfeito(a) e pode pedir demissão. Veja o motivo em Investir → Pessoas.", "bad")));
            _subscriptions.Add(bus.Subscribe<EmployeeResigned>(e => _hud.Toast($"{e.Name} pediu demissão (moral {e.Morale:0}). Reputação -{sim.Config.ReputationLossPerResignation} e a equipe ficou abalada.", "bad")));
            _subscriptions.Add(bus.Subscribe<TeamClimateChangedReputation>(e => _hud.Toast(e.Change > 0
                ? $"O bom clima da equipe corre no mercado: reputação +{e.Change}."
                : $"O clima ruim da equipe corre no mercado: reputação {e.Change}.", e.Change > 0 ? "good" : "bad")));
            _subscriptions.Add(bus.Subscribe<EmployeeRoleChanged>(e => _hud.Toast($"{e.Name} mudou para {Texts.Role(e.Role)} e está em integração.", null)));
            _subscriptions.Add(bus.Subscribe<SalaryAdjusted>(e => _hud.Toast($"Salário de {e.Name} ajustado para {Texts.Money(e.NewSalary, false)}.", "good")));
            _subscriptions.Add(bus.Subscribe<BenefitChanged>(e => _hud.Toast(e.Enabled
                ? $"{Texts.Name(e.BenefitId)} agora vale para toda a equipe."
                : $"{Texts.Name(e.BenefitId)} cortado: a moral da equipe caiu.", e.Enabled ? "good" : "bad")));
            _subscriptions.Add(bus.Subscribe<EmployeeFired>(e => _hud.Toast($"{e.Name} saiu da equipe. Rescisão: {Texts.Money(e.Severance, false)}.", "bad")));
            _subscriptions.Add(bus.Subscribe<FounderFocusChanged>(e => _hud.Toast($"Fundador agora foca em {Texts.Focus(e.Focus).ToLowerInvariant()}.", null, "founder.focus")));
            _subscriptions.Add(bus.Subscribe<WaitlistGaveUp>(e => _hud.Toast(e.ReputationLost > 0
                ? $"{e.Count} interessado(s) desistiram da fila de espera. Reputação -{e.ReputationLost}."
                : $"{e.Count} interessado(s) desistiram da fila de espera.", "bad")));
            _subscriptions.Add(bus.Subscribe<InternContractEnded>(e => _hud.Toast($"O estágio de {e.Name} terminou.", null)));
            _subscriptions.Add(bus.Subscribe<TaskOutsourced>(e => _hud.Toast($"Freelancer contratado: {Texts.Name(e.DefinitionId)} por {Texts.Money(e.Cost, false)}, entrega em {Texts.Date(e.DeliveryAt)}.", null)));
            _subscriptions.Add(bus.Subscribe<OperationProjectStarted>(e => _hud.Toast($"Projeto {Texts.Name(e.ProjectId)} começou ({Texts.Money(e.Cost, false)}). Já está no Backlog.", null)));
            _subscriptions.Add(bus.Subscribe<OperationProjectCompleted>(e => _hud.Toast(
                $"{Texts.Name(e.ProjectId)}: concluído. O retorno aparece em Investir → {(Operations.Find(sim.Config, e.ProjectId)?.ChannelLeadsPerDay > 0 ? "Comercial" : "Operação")}.", "good")));
            _subscriptions.Add(bus.Subscribe<InvestmentAccepted>(e => _hud.Toast($"{Texts.Name(e.RoundId)}: {Texts.Money(e.Amount, false)} em caixa por {Texts.Percent(e.Equity)} da empresa.", "good")));
            _subscriptions.Add(bus.Subscribe<InvestorQuarterClosed>(e =>
            {
                int misses = _session.Simulation.Config.InvestorMissesToOust;
                if (e.Met) _hud.Toast(e.Pressure == 0 ? "Meta do trimestre cumprida: o investidor está satisfeito." : $"Plano de cortes cumprido: a pressão baixou para {e.Pressure} de {misses}.", "good");
                else if (e.Pressure < misses - 1) _hud.Toast($"Meta do trimestre descumprida: aviso do investidor ({e.Pressure} de {misses}).", "bad");
                else if (e.Pressure < misses) _hud.Toast($"O investidor exige uma resposta ({e.Pressure} de {misses}). Veja em Metas.", "bad");
            }));
            _subscriptions.Add(bus.Subscribe<InvestorResponseChosen>(e => _hud.Toast(e.Austerity ? "Plano de cortes: sem contratar nem anunciar até o fim do trimestre." : "Você manteve a meta cheia.", null)));
            _subscriptions.Add(bus.Subscribe<InvestorBoughtOut>(e => _hud.Toast($"Participação recomprada por {Texts.Money(e.Price, false)}: a empresa é toda sua.", "good")));
            _subscriptions.Add(bus.Subscribe<CompanyGoalCompleted>(e => _hud.Toast($"Meta cumprida: {Texts.Name(e.GoalId)}. Reputação +{e.Reputation}.", "good")));
            _subscriptions.Add(bus.Subscribe<CompanyStageCompleted>(e => _hud.Toast($"Fase {Texts.Name(e.StageId)} completa! Reputação +{e.Reputation}.", "good")));
            _subscriptions.Add(bus.Subscribe<LoanTaken>(e => _hud.Toast($"Empréstimo de {Texts.Money(e.Amount, false)} liberado: {e.Installments}× de {Texts.Money(e.Installment, false)}.", "good")));
            _subscriptions.Add(bus.Subscribe<LoanPaidOff>(e => _hud.Toast(e.Early ? "Empréstimo quitado antecipadamente." : "Última parcela paga: empréstimo quitado.", "good")));
            _subscriptions.Add(bus.Subscribe<CandidatesRefreshed>(e => _hud.Toast($"{e.Count} novos currículos na aba Equipe.", null, "candidates")));
            _subscriptions.Add(bus.Subscribe<OfficeUpgraded>(e =>
            {
                _hud.Toast($"Mudança concluída: {Texts.Office(e.TierId)}.", "good");
                _officeDirty = true;
            }));
            _subscriptions.Add(bus.Subscribe<MonthClosed>(e =>
            {
                _monthHistory.Add(e);
                long net = e.Revenue.Cents - e.Expenses.Cents;
                _hud.Toast($"Fechamento de {Texts.MonthYear(e.Year, e.Month)}: resultado {Texts.Money(net, false)}.", net >= 0 ? "good" : "bad");
                _autosavePending = true;
            }));

            _hud.CloseOverlay();
            _hud.OnSimulationBound();
            _hud.SetHudVisible(true);
            _officeDirty = false;
            RebuildOffice();
            _employees.Bind(sim, _layout);
        }

        private void RebuildOffice()
        {
            _officeDirty = false;
            var sim = Simulation;
            string name = sim != null ? sim.State.CompanyName : "Fiscal Tycoon";
            int tier = sim != null ? sim.State.OfficeTier : 0;
            int capacity = sim != null ? sim.OfficeCapacity : 2;
            _layout = OfficeBuilder.Build(_officeRoot, tier, capacity, name);
            _rig.Frame(_layout.Bounds);
            _employees.Relayout(_layout);
        }

        private void ShowMainMenu()
        {
            _pauseMenuOpen = false;
            _gameOverShown = false;
            _speedIndex = 0;
            _monthHistory.Clear();
            _employees.Bind(null, null);
            RebuildOffice();
            _hud.ShowMainMenu(HasSaveInSlot(), $"v{_build.version} · build {_build.buildId}");
        }

        private void Unsubscribe()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
        }

        private bool HasSaveInSlot() => _session != null && _session.HasSave(SlotName);

        private bool Attempt(Action action, string what)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Game] {what} falhou: {ex}");
                _hud.Toast($"{what} falhou: {ex.Message}", "bad");
                return false;
            }
        }

        private static string ErrorMessage(string code)
        {
            switch (code)
            {
                case "game.over": return "O jogo acabou.";
                case "investor.round_taken": return "Essa rodada já foi usada nesta partida.";
                case "investor.under_pressure": return "Nenhum investidor novo entra com metas descumpridas.";
                case "investor.clients_required": return "Ainda faltam clientes para essa rodada.";
                case "investor.revenue_required": return "Ainda falta receita recorrente para essa rodada.";
                case "investor.reputation_required": return "Ainda falta reputação para essa rodada.";
                case "investor.austerity": return "O plano de cortes proíbe contratar e anunciar até o fim do trimestre.";
                case "investor.no_demand": return "O investidor não espera resposta agora.";
                case "investor.none": return "Não há participação para recomprar.";
                case "candidate.not_found": return "Esse candidato não está mais disponível.";
                case "office.full": return "Escritório lotado: mude para um espaço maior.";
                case "cash.insufficient": return "Caixa insuficiente.";
                case "employee.not_found": return "Funcionário não encontrado.";
                case "employee.is_founder": return "O fundador não pode ser demitido.";
                case "office.max_tier": return "Você já está no maior escritório.";
                case "task.not_found": return "Tarefa não encontrada.";
                case "task.invalid_priority": return "A prioridade vai de P0 a P5.";
                case "task.already_done": return "Essa tarefa já foi concluída.";
                case "product.not_ready": return "Termine o MVP do emissor antes.";
                case "line.unknown": return "Linha de produto desconhecida.";
                case "line.already_launched": return "Essa linha já está no mercado.";
                case "line.in_development": return "Essa linha já está em desenvolvimento.";
                case "line.office_required": return "Essa linha exige um escritório maior (equipe e estrutura).";
                case "line.requires_other": return "Essa linha depende de outra que ainda não foi lançada.";
                case "ads.invalid_level": return "Verba de anúncios inválida.";
                case "fair.unknown": return "Feira desconhecida.";
                case "fair.registered": return "Você já está inscrito nessa feira.";
                case "plan.unknown": return "Plano desconhecido.";
                case "plan.reputation_required": return "Reputação insuficiente para vender esse plano.";
                case "plan.last_offered": return "Mantenha pelo menos um plano à venda.";
                case "employee.role_no_tasks": return "Quem é de vendas não pega tarefas. Troque o papel antes.";
                case "employee.founder_has_no_role": return "O fundador não tem papel: use o foco dele.";
                case "role.invalid": return "Papel inválido.";
                case "salary.at_market": return "O salário já está no valor de mercado.";
                case "salary.not_adjustable": return "Só o salário de contratados CLT pode ser ajustado.";
                case "benefit.unknown": return "Benefício desconhecido.";
                case "employee.max_skill": return "Habilidade já está no máximo.";
                case "training.cooldown": return "Essa pessoa foi treinada há pouco tempo.";
                case "infra.max_level": return "A infraestrutura já está no nível máximo.";
                case "focus.invalid": return "Foco do fundador inválido.";
                case "signup.invalid_limit": return "O limite de vendas não pode ser negativo.";
                case "task.already_outsourced": return "Essa tarefa já está com um freelancer.";
                case "task.core_product": return "O MVP do emissor é o coração da empresa: não dá para terceirizar.";
                case "freelance.limit": return "Já há freelancers demais trabalhando ao mesmo tempo.";
                case "loan.active": return "Quite o empréstimo atual antes de pegar outro.";
                case "loan.invalid_amount": return "Valor de empréstimo abaixo do mínimo.";
                case "loan.over_limit": return "Valor acima do limite de crédito.";
                case "loan.none": return "Não há empréstimo para quitar.";
                case "project.unknown": return "Projeto desconhecido.";
                case "project.done": return "Esse projeto já está em operação.";
                case "project.in_development": return "Esse projeto já está em desenvolvimento.";
                case "project.office_required": return "Esse projeto exige um escritório maior.";
                case "project.requires_other": return "Esse projeto depende de outro que ainda não foi concluído.";
                default: return "Ação não permitida (" + code + ").";
            }
        }

        private static void SetupLighting()
        {
            var sun = FindAnyObjectByType<Light>();
            if (sun == null || sun.type != LightType.Directional)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.70f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.49f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.26f, 0.24f);
        }
    }
}
