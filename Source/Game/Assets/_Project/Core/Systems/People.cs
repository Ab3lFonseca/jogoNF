using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>De onde vem a moral para a qual a pessoa tende hoje. A soma, limitada a 0–100, é o alvo.</summary>
    public readonly struct MoraleBreakdown
    {
        public readonly double Base;
        public readonly double Salary;
        public readonly double Benefits;
        public readonly double Overload;
        public double Target => Math.Max(0.0, Math.Min(100.0, Base + Salary + Benefits + Overload));

        public MoraleBreakdown(double baseline, double salary, double benefits, double overload)
        {
            Base = baseline;
            Salary = salary;
            Benefits = benefits;
            Overload = overload;
        }
    }

    /// <summary>
    /// Pessoas: rendimento por papel, salário de mercado, benefícios e moral. Consultas puras sobre o estado;
    /// quem muda a moral e processa pedidos de demissão é o <see cref="MoraleSystem"/>.
    /// O fundador não tem papel nem moral: segue o foco escolhido e nunca sai.
    /// </summary>
    public static class People
    {
        // ---------- papéis ----------

        public static RoleDefinition Role(SimulationConfig config, EmployeeRole role)
        {
            foreach (var r in config.Roles) if (r.Role == role) return r;
            throw new InvalidOperationException($"Papel {role} sem definição.");
        }

        /// <summary>Incidentes e projetos internos: a especialidade de DevOps.</summary>
        public static bool IsOperationsTask(SimulationConfig config, TaskState task) =>
            task.DefinitionId == InfrastructureSystem.IncidentId || Operations.Find(config, task.DefinitionId) != null;

        /// <summary>Multiplicador de rendimento do papel nesta tarefa (1 = desenvolvedor).</summary>
        public static double TaskRate(SimulationConfig config, EmployeeState employee, TaskState task)
        {
            if (employee.IsFounder) return 1.0;
            var role = Role(config, employee.Role);
            if (task.Kind == TaskKind.Support) return role.SupportRate;
            return IsOperationsTask(config, task) ? role.OperationsRate : role.DevelopmentRate;
        }

        /// <summary>
        /// Ordem em que a pessoa escolhe tarefas sozinha: maior primeiro, depois a prioridade do backlog; -1 = não pega.
        /// Suporte não pega feature nem Nota Técnica por conta própria: rende pouco e prenderia a tarefa.
        /// </summary>
        public static int TaskPreference(SimulationConfig config, GameState state, EmployeeState employee, TaskState task)
        {
            if (employee.IsFounder)
                return state.FounderFocus == FounderFocus.Support && task.Kind == TaskKind.Support ? 1 : 0;
            switch (employee.Role)
            {
                case EmployeeRole.Sales: return -1;
                case EmployeeRole.Support: return task.Kind == TaskKind.Support ? 1 : task.Kind == TaskKind.Bug ? 0 : -1;
                case EmployeeRole.DevOps: return IsOperationsTask(config, task) ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>Se a pessoa está vendendo em vez de trabalhar no backlog.</summary>
        public static bool IsSelling(GameState state, EmployeeState employee) =>
            employee.IsFounder ? state.FounderFocus == FounderFocus.Sales : employee.Role == EmployeeRole.Sales;

        /// <summary>Fração do rendimento de alguém com habilidade 100: habilidade, integração, turno e moral.</summary>
        public static double Effectiveness(SimulationConfig config, EmployeeState employee, GameTime now) =>
            employee.Skill / 100.0 * WorkSystem.OnboardingFactor(config, employee, now) * WorkSystem.ShiftFactor(config, employee)
            * MoraleFactor(config, employee);

        /// <summary>Interessados por dia trazidos pela equipe de vendas, com rendimento decrescente.</summary>
        public static double SalesLeadsPerDay(SimulationConfig config, GameState state, GameTime now)
        {
            double raw = 0;
            foreach (var e in state.Employees)
                if (!e.IsFounder && e.Role == EmployeeRole.Sales) raw += config.SalesLeadsPerDayAtFullSkill * Effectiveness(config, e, now);
            return raw <= 0 ? 0.0 : config.SalesMaxLeadsPerDay * (1.0 - Math.Exp(-raw / config.SalesMaxLeadsPerDay));
        }

        /// <summary>Clientes a mais que a infraestrutura aguenta com DevOps cuidando dela (fração, com teto).</summary>
        public static double InfraCapacityBonus(SimulationConfig config, GameState state)
        {
            double bonus = 0;
            var now = new GameTime(state.NowMinutes);
            foreach (var e in state.Employees)
                if (!e.IsFounder && e.Role == EmployeeRole.DevOps) bonus += config.DevOpsInfraCapacityBonus * Effectiveness(config, e, now);
            return Math.Min(config.DevOpsMaxInfraCapacityBonus, bonus);
        }

        // ---------- salário ----------

        /// <summary>Salário de mercado para a habilidade e o papel, arredondado para R$ 50.</summary>
        public static long MarketSalaryCents(SimulationConfig config, int skill, EmployeeRole role) =>
            RoundSalary((config.SalaryBaseCents + config.SalaryPerSkillPointCents * (double)skill) * Role(config, role).SalaryFactor);

        internal static long RoundSalary(double cents)
        {
            const long step = 50_00;
            return Math.Max(step, (long)Math.Round(cents / step, MidpointRounding.AwayFromZero) * step);
        }

        /// <summary>Quanto o salário está acima (+) ou abaixo (−) do mercado, em fração. 0 para fundador e estagiário.</summary>
        public static double SalaryGap(SimulationConfig config, EmployeeState employee)
        {
            if (employee.IsFounder || employee.IsIntern) return 0.0;
            long market = MarketSalaryCents(config, employee.Skill, employee.Role);
            return (employee.MonthlySalaryCents - market) / (double)market;
        }

        // ---------- benefícios ----------

        /// <summary>Custo mensal, por contratado, dos benefícios ligados.</summary>
        public static long BenefitsPerPersonCents(SimulationConfig config, GameState state)
        {
            long total = 0;
            foreach (var b in config.Benefits) if (state.Benefits.Contains(b.Id)) total += b.MonthlyCostPerPersonCents;
            return total;
        }

        public static long MonthlyBenefitsCents(SimulationConfig config, GameState state) =>
            BenefitsPerPersonCents(config, state) * HiredCount(state);

        public static int HiredCount(GameState state)
        {
            int n = 0;
            foreach (var e in state.Employees) if (!e.IsFounder) n++;
            return n;
        }

        /// <summary>Multiplica o cansaço por minuto de trabalho dos contratados.</summary>
        public static double EnergyDrainFactor(SimulationConfig config, GameState state, EmployeeState employee)
        {
            if (employee.IsFounder || state.Benefits.Count == 0) return 1.0;
            double factor = 1.0;
            foreach (var b in config.Benefits) if (state.Benefits.Contains(b.Id)) factor *= b.EnergyDrainFactor;
            return factor;
        }

        // ---------- moral ----------

        /// <summary>Rendimento pela moral: 1 na moral base, sobe até o máximo em 100 e cai até o mínimo em 0.</summary>
        public static double MoraleFactor(SimulationConfig config, EmployeeState employee)
        {
            if (employee.IsFounder) return 1.0;
            double neutral = config.MoraleBase;
            return employee.Morale >= neutral
                ? 1.0 + (config.MoraleMaxProductivity - 1.0) * (employee.Morale - neutral) / (100.0 - neutral)
                : 1.0 - (1.0 - config.MoraleMinProductivity) * (neutral - employee.Morale) / neutral;
        }

        /// <summary>Alvo da moral, por componente. <paramref name="load"/> é a carga atual da equipe.</summary>
        public static MoraleBreakdown Morale(SimulationConfig config, GameState state, EmployeeState employee, double load)
        {
            double salary = Math.Max(-config.MoraleMaxSalaryPenalty, Math.Min(config.MoraleMaxSalaryBonus,
                SalaryGap(config, employee) * config.MoralePerSalaryGap));
            double benefits = 0;
            foreach (var b in config.Benefits) if (state.Benefits.Contains(b.Id)) benefits += b.MoraleBonus;
            double overload = load > 1.0 ? -Math.Min(config.MoraleMaxOverloadPenalty, (load - 1.0) * config.MoralePerOverload) : 0.0;
            return new MoraleBreakdown(config.MoraleBase, salary, benefits, overload);
        }

        /// <summary>Moral média dos contratados; null sem contratados.</summary>
        public static double? AverageMorale(GameState state)
        {
            double sum = 0;
            int n = 0;
            foreach (var e in state.Employees)
            {
                if (e.IsFounder) continue;
                sum += e.Morale;
                n++;
            }
            return n == 0 ? (double?)null : sum / n;
        }

        /// <summary>Reputação que o clima da equipe dará (ou tirará) na próxima virada de mês.</summary>
        public static int ClimateReputation(SimulationConfig config, GameState state)
        {
            if (HiredCount(state) < config.ClimateMinTeam) return 0;
            double average = AverageMorale(state).GetValueOrDefault();
            return average >= config.ClimateGoodMorale ? config.ClimateReputationPerMonth
                : average < config.ClimateBadMorale ? -config.ClimateReputationPerMonth : 0;
        }

        /// <summary>Chance mensal de pedir demissão com a moral atual; 0 a partir do limite de risco.</summary>
        public static double MonthlyResignChance(SimulationConfig config, EmployeeState employee)
        {
            if (employee.IsFounder || employee.Morale >= config.MoraleRiskThreshold) return 0.0;
            return config.ResignMaxMonthlyChance * (config.MoraleRiskThreshold - employee.Morale) / config.MoraleRiskThreshold;
        }
    }

    /// <summary>
    /// Uma vez por dia: lança o custo dos benefícios, aproxima a moral de cada contratado do alvo, avisa quem
    /// entrou em risco e sorteia pedidos de demissão (só para quem está em risco). Na virada do mês, o clima da equipe
    /// muda a reputação.
    /// </summary>
    public sealed class MoraleSystem : ISimulationSystem
    {
        private const double DaysPerMonth = 30.0;

        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;
        private readonly ISimulationLogger _logger;

        public MoraleSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng, ISimulationLogger logger)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay || People.HiredCount(_state) == 0) return;

            _state.BenefitsAccruedCents += FinanceSystem.RoundCents(People.MonthlyBenefitsCents(_config, _state) / DaysPerMonth);

            if (context.Now.IsStartOfMonth) ApplyClimate(context.Now);

            double load = Workload.Load(_config, _state, context.Now);
            for (int i = _state.Employees.Count - 1; i >= 0; i--)
            {
                var e = _state.Employees[i];
                if (e.IsFounder) continue;

                double before = e.Morale;
                double target = People.Morale(_config, _state, e, load).Target;
                double step = _config.MoraleChangePerDay;
                e.Morale = before + Math.Max(-step, Math.Min(step, target - before));

                if (before >= _config.MoraleRiskThreshold && e.Morale < _config.MoraleRiskThreshold)
                    _bus.Publish(new EmployeeAtRisk(context.Now, e.Id, e.Name, e.Morale));

                double chance = People.MonthlyResignChance(_config, e) / DaysPerMonth;
                if (chance <= 0 || !_rng.Chance(chance)) continue;
                Staff.ReleaseTasks(_state, e.Id);
                _state.Employees.RemoveAt(i);
                _state.Reputation = Math.Max(0, _state.Reputation - _config.ReputationLossPerResignation);
                foreach (var colleague in _state.Employees)
                    if (!colleague.IsFounder) colleague.Morale = Math.Max(0.0, colleague.Morale - _config.ResignationMoraleShock);
                _bus.Publish(new EmployeeResigned(context.Now, e.Id, e.Name, e.Morale));
                _logger.Info($"[RH] {e.Name} pediu demissão (moral {e.Morale:0}).");
            }
        }

        private void ApplyClimate(GameTime now)
        {
            int change = People.ClimateReputation(_config, _state);
            if (change == 0) return;
            int before = _state.Reputation;
            _state.Reputation = Math.Max(0, Math.Min(100, before + change));
            if (_state.Reputation != before) _bus.Publish(new TeamClimateChangedReputation(now, _state.Reputation - before));
        }
    }
}
