using System;
using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;

namespace Game.Core
{
    /// <summary>
    /// Raiz da simulação: dona do estado, do relógio, do RNG e da ordem dos sistemas.
    /// A apresentação chama <see cref="Advance"/> (a velocidade do jogo decide quantos minutos
    /// por frame), envia comandos por <see cref="Execute"/> e assina <see cref="Events"/>.
    /// </summary>
    public sealed class Simulation
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly DeterministicRandom _rng;
        private readonly List<ISimulationSystem> _systems;
        private readonly ISimulationLogger _logger;

        public EventBus Events { get; }
        public GameTime Now => new GameTime(_state.NowMinutes);
        public bool IsGameOver => _state.IsBankrupt || _state.IsFounderOusted;

        public Simulation(GameState state, SimulationConfig config, ISimulationLogger logger = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();
            _logger = logger ?? NullSimulationLogger.Instance;

            _rng = new DeterministicRandom(1);
            _rng.State = state.RngState != 0 ? state.RngState : throw new ArgumentException("GameState.RngState não inicializado.", nameof(state));

            Events = new EventBus(_logger);

            // A ordem é parte do contrato (e do determinismo):
            // relatório de operação → trabalho → fisco → geração de backlog → aquisição → infraestrutura → recrutamento →
            // moral e demissões → satisfação/churn → financeiro → investidor → metas por fase. O churn roda antes do fechamento para que quem cancela não pague o mês.
            _systems = new List<ISimulationSystem>
            {
                new OperationsSystem(_state),
                new WorkSystem(_state, _config, Events),
                new RegulatorySystem(_state, _config, Events, _rng, _logger),
                new BacklogGenerationSystem(_state, _config, Events, _rng),
                new ClientSystem(_state, _config, Events, _rng),
                new InfrastructureSystem(_state, _config, Events, _rng),
                new RecruitmentSystem(_state, _config, Events, _rng),
                new MoraleSystem(_state, _config, Events, _rng, _logger),
                new CustomerSuccessSystem(_state, _config, Events, _rng, _logger),
                new FinanceSystem(_state, _config, Events, _logger),
                new InvestorSystem(_state, _config, Events, _logger),
                new CompanyGoalSystem(_state, _config, Events),
            };
        }

        /// <summary>
        /// Avança a simulação minuto a minuto. Para antes do fim se o jogo acabar (falência ou perda do comando).
        /// </summary>
        /// <returns>Minutos efetivamente simulados.</returns>
        public long Advance(long minutes)
        {
            if (minutes < 0) throw new ArgumentOutOfRangeException(nameof(minutes));
            long simulated = 0;
            for (; simulated < minutes && !IsGameOver; simulated++)
            {
                _state.NowMinutes++;
                var context = new TickContext(new GameTime(_state.NowMinutes));
                foreach (var system in _systems) system.Tick(in context);
                _state.RngState = _rng.State;
                Events.Flush();
            }
            return simulated;
        }

        public long AdvanceDays(int days) => Advance((long)days * GameTime.MinutesPerDay);

        /// <summary>Atribui uma tarefa a um funcionário, tirando-a de quem a fazia.</summary>
        public CommandResult Execute(AssignTaskCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");

            var task = _state.Tasks.Find(t => t.Id == command.TaskId);
            if (task == null) return CommandResult.Fail("task.not_found", $"Tarefa {command.TaskId}");
            if (task.Status == TaskStatus.Done) return CommandResult.Fail("task.already_done");

            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (!employee.IsFounder && employee.Role == EmployeeRole.Sales) return CommandResult.Fail("employee.role_no_tasks");

            if (task.AssigneeId != 0 && task.AssigneeId != employee.Id)
            {
                var previous = _state.Employees.Find(e => e.Id == task.AssigneeId);
                if (previous != null) previous.CurrentTaskId = 0;
            }

            task.AssigneeId = employee.Id;
            task.Status = TaskStatus.InProgress;
            employee.CurrentTaskId = task.Id;
            return CommandResult.Ok();
        }

        /// <summary>Muda a prioridade de uma tarefa aberta. Não interrompe quem já está nela.</summary>
        public CommandResult Execute(SetTaskPriorityCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (command.Priority < SetTaskPriorityCommand.MinPriority || command.Priority > SetTaskPriorityCommand.MaxPriority)
                return CommandResult.Fail("task.invalid_priority", $"Prioridade {command.Priority}");

            var task = _state.Tasks.Find(t => t.Id == command.TaskId);
            if (task == null) return CommandResult.Fail("task.not_found", $"Tarefa {command.TaskId}");
            if (task.Status == TaskStatus.Done) return CommandResult.Fail("task.already_done");

            task.Priority = command.Priority;
            return CommandResult.Ok();
        }

        /// <summary>Contrata um candidato da leva atual. Paga o processo seletivo na hora.</summary>
        public CommandResult Execute(HireCandidateCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");

            var candidate = _state.Candidates.Find(c => c.Id == command.CandidateId);
            if (candidate == null) return CommandResult.Fail("candidate.not_found", $"Candidato {command.CandidateId}");
            if (_state.Investor.Austerity) return CommandResult.Fail("investor.austerity");
            if (_state.Employees.Count >= OfficeCapacity) return CommandResult.Fail("office.full", $"Capacidade {OfficeCapacity}");
            if (_state.CashCents < _config.RecruitmentCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= _config.RecruitmentCostCents;
            _state.Candidates.Remove(candidate);
            var employee = new EmployeeState
            {
                Id = _state.AllocateId(),
                Name = candidate.Name,
                Skill = candidate.Skill,
                Energy = 100,
                MonthlySalaryCents = candidate.MonthlySalaryCents,
                HiredAtMinutes = _state.NowMinutes,
                IsIntern = candidate.IsIntern,
                Role = candidate.Role,
                RoleSinceMinutes = _state.NowMinutes,
                Morale = _config.MoraleAtHiring,
                ContractEndsAtMinutes = candidate.IsIntern ? _state.NowMinutes + (long)_config.InternContractDays * GameTime.MinutesPerDay : 0,
            };
            _state.Employees.Add(employee);
            PublishNow(new EmployeeHired(Now, employee.Id, employee.Name, employee.Skill, new Money(employee.MonthlySalaryCents)));
            _logger.Info($"[RH] Contratado(a) {employee.Name}, habilidade {employee.Skill}, salário {new Money(employee.MonthlySalaryCents)}.");
            return CommandResult.Ok();
        }

        /// <summary>Demite um funcionário (nunca o fundador). A rescisão sai do caixa na hora.</summary>
        public CommandResult Execute(FireEmployeeCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");

            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (employee.IsFounder) return CommandResult.Fail("employee.is_founder");

            Staff.ReleaseTasks(_state, employee.Id);

            // Estágio não tem multa rescisória.
            var severance = employee.IsIntern ? Money.Zero : new Money(FinanceSystem.RoundCents(employee.MonthlySalaryCents * _config.SeveranceSalaries));
            _state.CashCents -= severance.Cents;
            _state.Employees.Remove(employee);
            PublishNow(new EmployeeFired(Now, employee.Id, employee.Name, severance));
            _logger.Info($"[RH] Demitido(a) {employee.Name}, rescisão {severance}.");
            return CommandResult.Ok();
        }

        /// <summary>Troca o papel de um contratado. A integração recomeça; o salário não muda, mas o de mercado sim.</summary>
        public CommandResult Execute(SetEmployeeRoleCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (!Enum.IsDefined(typeof(EmployeeRole), command.Role)) return CommandResult.Fail("role.invalid", command.Role.ToString());
            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (employee.IsFounder) return CommandResult.Fail("employee.founder_has_no_role");
            if (employee.Role == command.Role) return CommandResult.Ok();

            Staff.ReleaseTasks(_state, employee.Id);
            employee.Role = command.Role;
            employee.RoleSinceMinutes = _state.NowMinutes;
            PublishNow(new EmployeeRoleChanged(Now, employee.Id, employee.Name, employee.Role));
            return CommandResult.Ok();
        }

        /// <summary>Sobe o salário de um contratado até o de mercado para a habilidade e o papel atuais.</summary>
        public CommandResult Execute(AdjustSalaryCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (employee.IsFounder || employee.IsIntern) return CommandResult.Fail("salary.not_adjustable");
            long market = People.MarketSalaryCents(_config, employee.Skill, employee.Role);
            if (employee.MonthlySalaryCents >= market) return CommandResult.Fail("salary.at_market");

            employee.MonthlySalaryCents = market;
            PublishNow(new SalaryAdjusted(Now, employee.Id, employee.Name, new Money(market)));
            return CommandResult.Ok();
        }

        /// <summary>Liga ou corta um benefício para todos os contratados. Cortar derruba a moral na hora.</summary>
        public CommandResult Execute(SetBenefitCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (!_config.Benefits.Exists(b => b.Id == command.BenefitId)) return CommandResult.Fail("benefit.unknown", command.BenefitId);
            if (_state.Benefits.Contains(command.BenefitId) == command.Enabled) return CommandResult.Ok();

            if (command.Enabled) _state.Benefits.Add(command.BenefitId);
            else
            {
                _state.Benefits.Remove(command.BenefitId);
                foreach (var e in _state.Employees)
                    if (!e.IsFounder) e.Morale = Math.Max(0.0, e.Morale - _config.BenefitCutMoralePenalty);
            }
            PublishNow(new BenefitChanged(Now, command.BenefitId, command.Enabled));
            _logger.Info($"[RH] Benefício {command.BenefitId} {(command.Enabled ? "ligado" : "cortado")}.");
            return CommandResult.Ok();
        }

        /// <summary>Muda para o próximo nível de escritório (mais capacidade, aluguel maior).</summary>
        public CommandResult Execute(UpgradeOfficeCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            int next = _state.OfficeTier + 1;
            if (next >= _config.OfficeTiers.Count) return CommandResult.Fail("office.max_tier");
            var tier = _config.OfficeTiers[next];
            if (_state.CashCents < tier.UpgradeCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= tier.UpgradeCostCents;
            _state.OfficeTier = next;
            PublishNow(new OfficeUpgraded(Now, next, tier.Id, new Money(tier.UpgradeCostCents)));
            _logger.Info($"[Escritório] Mudança para {tier.Id} (capacidade {tier.Capacity}).");
            return CommandResult.Ok();
        }

        /// <summary>Começa o desenvolvimento de uma linha de produto: paga o custo e põe a tarefa no backlog.</summary>
        public CommandResult Execute(StartProductLineCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var line = ProductLines.Find(_config, command.LineId);
            string reason = ProductLines.BlockReason(_config, _state, line);
            if (reason != null) return CommandResult.Fail(reason, command.LineId);

            _state.CashCents -= line.LaunchCostCents;
            var task = Backlog.Add(_state, Events, Now, line.Id, TaskKind.Feature, line.DevelopmentEffort, unlocksFeature: line.Id);
            Events.Publish(new ProductLineStarted(Now, line.Id, task.Id, new Money(line.LaunchCostCents)));
            Events.Flush();
            _logger.Info($"[Produto] Desenvolvimento de {line.Id} iniciado ({line.DevelopmentEffort} pontos).");
            return CommandResult.Ok();
        }

        /// <summary>Começa um projeto interno de operação: paga o custo e põe a tarefa no backlog.</summary>
        public CommandResult Execute(StartOperationProjectCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var project = Operations.Find(_config, command.ProjectId);
            string reason = Operations.BlockReason(_config, _state, project);
            if (reason != null) return CommandResult.Fail(reason, command.ProjectId);

            _state.CashCents -= project.CostCents;
            if (!string.IsNullOrEmpty(project.ChannelId)) Commercial.RecordSpend(_state, project.ChannelId, project.CostCents);
            var task = Backlog.Add(_state, Events, Now, project.Id, TaskKind.Feature, project.DevelopmentEffort);
            PublishNow(new OperationProjectStarted(Now, project.Id, task.Id, new Money(project.CostCents)));
            _logger.Info($"[Operação] Projeto {project.Id} iniciado ({project.DevelopmentEffort} pontos).");
            return CommandResult.Ok();
        }

        /// <summary>Muda a verba mensal de anúncios. É cobrada por dia de uso, no fechamento do mês.</summary>
        public CommandResult Execute(SetAdBudgetCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (command.Level < 0 || command.Level >= _config.AdMonthlyBudgetsCents.Count) return CommandResult.Fail("ads.invalid_level", $"Nível {command.Level}");
            if (command.Level > 0 && _state.Investor.Austerity) return CommandResult.Fail("investor.austerity");
            if (command.Level > 0 && !_state.Product.IsMarketReady) return CommandResult.Fail("product.not_ready");
            if (_state.AdBudgetLevel == command.Level) return CommandResult.Ok();
            _state.AdBudgetLevel = command.Level;
            _logger.Info($"[Comercial] Verba de anúncios: {new Money(Commercial.AdBudgetCents(_config, command.Level))}/mês.");
            return CommandResult.Ok();
        }

        /// <summary>Começa ou encerra a parceria com contadores. Cobrada por dia de uso, no fechamento do mês.</summary>
        public CommandResult Execute(SetAccountantPartnershipCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (command.Active && _state.Investor.Austerity) return CommandResult.Fail("investor.austerity");
            if (command.Active && !_state.Product.IsMarketReady) return CommandResult.Fail("product.not_ready");
            if (_state.AccountantPartnership == command.Active) return CommandResult.Ok();
            _state.AccountantPartnership = command.Active;
            _logger.Info($"[Comercial] Parceria com contadores {(command.Active ? "iniciada" : "encerrada")}.");
            return CommandResult.Ok();
        }

        /// <summary>Paga a inscrição na próxima edição de uma feira.</summary>
        public CommandResult Execute(RegisterFairCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var fair = Commercial.FindFair(_config, command.FairId);
            if (_state.Investor.Austerity) return CommandResult.Fail("investor.austerity");
            string reason = Commercial.FairBlockReason(_config, _state, fair, Now);
            if (reason != null) return CommandResult.Fail(reason, command.FairId);

            var start = Commercial.NextFairStart(_config, fair, Now);
            _state.CashCents -= fair.CostCents;
            _state.FairRegistrations.Add(new FairRegistrationState
            {
                FairId = fair.Id,
                StartsAtMinutes = start.TotalMinutes,
                EndsAtMinutes = start.TotalMinutes + (long)fair.LeadDays * GameTime.MinutesPerDay,
            });
            Commercial.RecordSpend(_state, Commercial.Fairs, fair.CostCents);
            PublishNow(new FairRegistered(Now, fair.Id, start, new Money(fair.CostCents)));
            _logger.Info($"[Comercial] Inscrição em {fair.Id}, {start}, por {new Money(fair.CostCents)}.");
            return CommandResult.Ok();
        }

        /// <summary>Passa a oferecer ou deixa de oferecer um plano a clientes novos. Quem já assinou mantém o seu.</summary>
        public CommandResult Execute(SetPlanOfferedCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            string reason = Commercial.PlanBlockReason(_config, _state, command.PlanId, command.Offered);
            if (reason != null) return CommandResult.Fail(reason, command.PlanId);
            if (_state.OfferedPlans.Contains(command.PlanId) == command.Offered) return CommandResult.Ok();

            if (command.Offered) _state.OfferedPlans.Add(command.PlanId);
            else _state.OfferedPlans.Remove(command.PlanId);
            _logger.Info($"[Comercial] Plano {command.PlanId} {(command.Offered ? "oferecido" : "retirado")}.");
            return CommandResult.Ok();
        }

        /// <summary>Treina um funcionário: habilidade sobe na hora; novo treino só depois do intervalo.</summary>
        public CommandResult Execute(TrainEmployeeCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (employee.Skill >= 100) return CommandResult.Fail("employee.max_skill");
            if (!CanTrainNow(employee)) return CommandResult.Fail("training.cooldown");
            if (_state.CashCents < _config.TrainingCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= _config.TrainingCostCents;
            employee.Skill = Math.Min(100, employee.Skill + _config.TrainingSkillGain);
            employee.LastTrainedAtMinutes = _state.NowMinutes;
            PublishNow(new EmployeeTrained(Now, employee.Id, employee.Name, employee.Skill));
            return CommandResult.Ok();
        }

        /// <summary>Se o funcionário já pode ser treinado de novo (nunca treinado ou intervalo cumprido).</summary>
        public bool CanTrainNow(EmployeeState employee) =>
            employee.LastTrainedAtMinutes < 0
            || _state.NowMinutes - employee.LastTrainedAtMinutes >= (long)_config.TrainingCooldownDays * GameTime.MinutesPerDay;

        /// <summary>Sobe a infraestrutura para o próximo nível (mais clientes suportados, custo mensal maior).</summary>
        public CommandResult Execute(UpgradeInfraCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            int next = _state.InfraLevel + 1;
            if (next >= _config.InfraLevels.Count) return CommandResult.Fail("infra.max_level");
            var level = _config.InfraLevels[next];
            if (_state.CashCents < level.UpgradeCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= level.UpgradeCostCents;
            _state.InfraLevel = next;
            PublishNow(new InfraUpgraded(Now, next, level.Id, new Money(level.UpgradeCostCents)));
            _logger.Info($"[Infra] Migração para {level.Id} (capacidade {level.ClientCapacity} clientes).");
            return CommandResult.Ok();
        }

        /// <summary>Muda o foco do fundador. A tarefa atual dele volta ao backlog, com o progresso.</summary>
        public CommandResult Execute(SetFounderFocusCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (!Enum.IsDefined(typeof(FounderFocus), command.Focus)) return CommandResult.Fail("focus.invalid");
            if (_state.FounderFocus == command.Focus) return CommandResult.Ok();

            _state.FounderFocus = command.Focus;
            var founder = _state.Employees.Find(e => e.IsFounder);
            if (founder != null) Staff.ReleaseTasks(_state, founder.Id);
            PublishNow(new FounderFocusChanged(Now, command.Focus));
            return CommandResult.Ok();
        }

        /// <summary>Limite de clientes novos por mês (0 = sem limite). Quem passar do limite vai para a lista de espera.</summary>
        public CommandResult Execute(SetSignupLimitCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (command.Limit < 0) return CommandResult.Fail("signup.invalid_limit");
            _state.MonthlySignupLimit = command.Limit;
            return CommandResult.Ok();
        }

        /// <summary>Preço e prazo de um freelancer para o que falta da tarefa.</summary>
        public static (long costCents, int days) FreelanceQuote(SimulationConfig config, TaskState task)
        {
            double remaining = Math.Max(1.0, task.EffortPoints - task.Progress);
            long cost = (long)Math.Ceiling(remaining) * config.FreelancePricePerPointCents;
            int days = Math.Max(1, (int)Math.Ceiling(remaining / config.FreelancePointsPerDay));
            return (cost, days);
        }

        public int OutsourcedCount
        {
            get
            {
                int n = 0;
                foreach (var t in _state.Tasks) if (t.Status != TaskStatus.Done && t.OutsourcedUntilMinutes != 0) n++;
                return n;
            }
        }

        /// <summary>
        /// Paga um freelancer para entregar a tarefa. O MVP do emissor não pode ser terceirizado:
        /// o produto central é construído pela empresa.
        /// </summary>
        public CommandResult Execute(OutsourceTaskCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var task = Backlog.Find(_state, command.TaskId);
            if (task == null) return CommandResult.Fail("task.not_found", $"Tarefa {command.TaskId}");
            if (task.Status == TaskStatus.Done) return CommandResult.Fail("task.already_done");
            if (task.OutsourcedUntilMinutes != 0) return CommandResult.Fail("task.already_outsourced");
            if (task.MakesProductMarketReady) return CommandResult.Fail("task.core_product");
            if (OutsourcedCount >= _config.FreelanceMaxConcurrent) return CommandResult.Fail("freelance.limit");
            var (cost, days) = FreelanceQuote(_config, task);
            if (_state.CashCents < cost) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= cost;
            if (task.AssigneeId != 0)
            {
                var assignee = _state.Employees.Find(e => e.Id == task.AssigneeId);
                if (assignee != null) assignee.CurrentTaskId = 0;
                task.AssigneeId = 0;
            }
            task.Status = TaskStatus.InProgress;
            task.OutsourcedUntilMinutes = _state.NowMinutes + (long)days * GameTime.MinutesPerDay;
            PublishNow(new TaskOutsourced(Now, task.Id, task.DefinitionId, new Money(cost), new GameTime(task.OutsourcedUntilMinutes)));
            _logger.Info($"[Freelancer] Tarefa {task.Id} ({task.DefinitionId}) por {new Money(cost)}, entrega em {days} dia(s).");
            return CommandResult.Ok();
        }

        /// <summary>Toma um empréstimo de capital de giro (tabela Price). Um por vez, dentro do limite.</summary>
        public CommandResult Execute(TakeLoanCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (_state.LoanInstallmentsLeft > 0) return CommandResult.Fail("loan.active");
            if (command.AmountCents < _config.LoanMinAmountCents) return CommandResult.Fail("loan.invalid_amount");
            if (command.AmountCents > FinanceSystem.LoanLimitCents(_config, _state)) return CommandResult.Fail("loan.over_limit");

            _state.CashCents += command.AmountCents;
            _state.LoanBalanceCents = command.AmountCents;
            _state.LoanInstallmentCents = FinanceSystem.LoanInstallmentCents(_config, command.AmountCents);
            _state.LoanInstallmentsLeft = _config.LoanInstallments;
            PublishNow(new LoanTaken(Now, new Money(command.AmountCents), new Money(_state.LoanInstallmentCents), _state.LoanInstallmentsLeft));
            _logger.Info($"[Financeiro] Empréstimo de {new Money(command.AmountCents)} em {_state.LoanInstallmentsLeft}× de {new Money(_state.LoanInstallmentCents)}.");
            return CommandResult.Ok();
        }

        /// <summary>Quita o empréstimo pagando o saldo devedor (sem os juros futuros).</summary>
        public CommandResult Execute(PayOffLoanCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (_state.LoanInstallmentsLeft <= 0) return CommandResult.Fail("loan.none");
            if (_state.CashCents < _state.LoanBalanceCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= _state.LoanBalanceCents;
            _state.LoanBalanceCents = 0;
            _state.LoanInstallmentCents = 0;
            _state.LoanInstallmentsLeft = 0;
            PublishNow(new LoanPaidOff(Now, early: true));
            return CommandResult.Ok();
        }

        public int OfficeCapacity => _config.OfficeTiers[Math.Max(0, Math.Min(_config.OfficeTiers.Count - 1, _state.OfficeTier))].Capacity;

        public SimulationConfig Config => _config;

        /// <summary>Comandos rodam fora do tick: o evento é entregue imediatamente.</summary>
        /// <summary>Aceita uma rodada: o dinheiro entra na hora, e a primeira meta tem pelo menos quase um trimestre de prazo.</summary>
        public CommandResult Execute(AcceptInvestmentCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            var round = Investors.Find(_config, command.RoundId);
            string reason = Investors.BlockReason(_state, round);
            if (reason != null) return CommandResult.Fail(reason, command.RoundId);

            long amount = Investors.OfferCents(round, _state);
            var investor = _state.Investor;
            _state.CashCents += amount;
            investor.RoundsTaken.Add(round.Id);
            investor.Equity += round.Equity;
            investor.InvestedCents += amount;
            var end = Investors.NextQuarterStart(Now);
            if (end.TotalMinutes - _state.NowMinutes < (long)_config.InvestorMinFirstGoalDays * GameTime.MinutesPerDay) end = Investors.NextQuarterStart(end);
            Investors.StartQuarter(_config, _state, end);
            PublishNow(new InvestmentAccepted(Now, round.Id, new Money(amount), round.Equity));
            _logger.Info($"[Investidor] {round.Id}: {new Money(amount)} por {round.Equity:P0}.");
            return CommandResult.Ok();
        }

        /// <summary>Responde à exigência do investidor. Não responder no prazo equivale à meta cheia.</summary>
        public CommandResult Execute(RespondToInvestorCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (!Investors.AwaitsResponse(_state)) return CommandResult.Fail("investor.no_demand");
            _state.Investor.ResponseUntilMinutes = 0;
            _state.Investor.Austerity = command.Austerity;
            if (command.Austerity)
            {
                _state.AdBudgetLevel = 0;
                _state.AccountantPartnership = false;
            }
            PublishNow(new InvestorResponseChosen(Now, command.Austerity));
            _logger.Info($"[Investidor] Resposta: {(command.Austerity ? "plano de cortes" : "meta cheia")}.");
            return CommandResult.Ok();
        }

        /// <summary>Recompra toda a participação. Acabam as metas e a distribuição; as rodadas não voltam.</summary>
        public CommandResult Execute(BuyOutInvestorCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (IsGameOver) return CommandResult.Fail("game.over");
            if (!Investors.IsActive(_state)) return CommandResult.Fail("investor.none");
            long price = Investors.BuybackCents(_config, _state);
            if (_state.CashCents < price) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= price;
            var old = _state.Investor;
            _state.Investor = new InvestorState
            {
                RoundsTaken = old.RoundsTaken,
                DistributedCents = old.DistributedCents,
                GoalsMet = old.GoalsMet,
                GoalsMissed = old.GoalsMissed,
            };
            PublishNow(new InvestorBoughtOut(Now, new Money(price)));
            _logger.Info($"[Investidor] Participação recomprada por {new Money(price)}.");
            return CommandResult.Ok();
        }

        private void PublishNow(IDomainEvent e)
        {
            Events.Publish(e);
            Events.Flush();
        }

        /// <summary>Estado atual, para salvar. Não modificar a instância retornada fora do núcleo.</summary>
        public GameState State => _state;
    }

    public sealed class HireCandidateCommand
    {
        public int CandidateId { get; }
        public HireCandidateCommand(int candidateId) => CandidateId = candidateId;
    }

    public sealed class FireEmployeeCommand
    {
        public int EmployeeId { get; }
        public FireEmployeeCommand(int employeeId) => EmployeeId = employeeId;
    }

    public sealed class UpgradeOfficeCommand { }

    public sealed class UpgradeInfraCommand { }

    public sealed class SetFounderFocusCommand
    {
        public FounderFocus Focus { get; }
        public SetFounderFocusCommand(FounderFocus focus) => Focus = focus;
    }

    public sealed class SetSignupLimitCommand
    {
        public int Limit { get; }
        public SetSignupLimitCommand(int limit) => Limit = limit;
    }

    public sealed class OutsourceTaskCommand
    {
        public int TaskId { get; }
        public OutsourceTaskCommand(int taskId) => TaskId = taskId;
    }

    public sealed class TakeLoanCommand
    {
        public long AmountCents { get; }
        public TakeLoanCommand(long amountCents) => AmountCents = amountCents;
    }

    public sealed class PayOffLoanCommand { }

    public sealed class AcceptInvestmentCommand
    {
        public string RoundId { get; }
        public AcceptInvestmentCommand(string roundId) => RoundId = roundId;
    }

    public sealed class RespondToInvestorCommand
    {
        /// <summary>true = plano de cortes; false = manter a meta cheia.</summary>
        public bool Austerity { get; }
        public RespondToInvestorCommand(bool austerity) => Austerity = austerity;
    }

    public sealed class BuyOutInvestorCommand { }

    public sealed class StartProductLineCommand
    {
        public string LineId { get; }
        public StartProductLineCommand(string lineId) => LineId = lineId;
    }

    public sealed class StartOperationProjectCommand
    {
        public string ProjectId { get; }
        public StartOperationProjectCommand(string projectId) => ProjectId = projectId;
    }

    public sealed class SetAdBudgetCommand
    {
        /// <summary>Índice em <c>SimulationConfig.AdMonthlyBudgetsCents</c>; 0 desliga.</summary>
        public int Level { get; }
        public SetAdBudgetCommand(int level) => Level = level;
    }

    public sealed class SetAccountantPartnershipCommand
    {
        public bool Active { get; }
        public SetAccountantPartnershipCommand(bool active) => Active = active;
    }

    public sealed class RegisterFairCommand
    {
        public string FairId { get; }
        public RegisterFairCommand(string fairId) => FairId = fairId;
    }

    public sealed class SetPlanOfferedCommand
    {
        public string PlanId { get; }
        public bool Offered { get; }

        public SetPlanOfferedCommand(string planId, bool offered)
        {
            PlanId = planId;
            Offered = offered;
        }
    }

    public sealed class SetEmployeeRoleCommand
    {
        public int EmployeeId { get; }
        public EmployeeRole Role { get; }

        public SetEmployeeRoleCommand(int employeeId, EmployeeRole role)
        {
            EmployeeId = employeeId;
            Role = role;
        }
    }

    public sealed class AdjustSalaryCommand
    {
        public int EmployeeId { get; }
        public AdjustSalaryCommand(int employeeId) => EmployeeId = employeeId;
    }

    public sealed class SetBenefitCommand
    {
        public string BenefitId { get; }
        public bool Enabled { get; }

        public SetBenefitCommand(string benefitId, bool enabled)
        {
            BenefitId = benefitId;
            Enabled = enabled;
        }
    }

    public sealed class TrainEmployeeCommand
    {
        public int EmployeeId { get; }
        public TrainEmployeeCommand(int employeeId) => EmployeeId = employeeId;
    }

    public sealed class SetTaskPriorityCommand
    {
        public const int MinPriority = 0;
        public const int MaxPriority = 5;

        public int TaskId { get; }
        public int Priority { get; }

        public SetTaskPriorityCommand(int taskId, int priority)
        {
            TaskId = taskId;
            Priority = priority;
        }
    }

    public sealed class AssignTaskCommand
    {
        public int TaskId { get; }
        public int EmployeeId { get; }

        public AssignTaskCommand(int taskId, int employeeId)
        {
            TaskId = taskId;
            EmployeeId = employeeId;
        }
    }
}
