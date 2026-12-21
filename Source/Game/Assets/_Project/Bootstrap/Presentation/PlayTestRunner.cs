using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Core;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;
using UnityEngine;

namespace Game.Bootstrap.Presentation
{
    /// <summary>
    /// Teste automatizado da camada jogável no executável (--play-test): cria campanha pela mesma
    /// API dos botões, contrata, acelera o tempo, abre cada painel, muda de escritório, salva,
    /// volta ao menu e carrega. Captura telas e falha se houver erro ou exceção no log.
    /// Usa o slot "playtest" para não tocar no save do jogador.
    /// </summary>
    public sealed class PlayTestRunner : MonoBehaviour
    {
        private GameController _ctl;
        private string _reportPath;
        private string _screenshotDir;
        private readonly List<string> _steps = new List<string>();
        private readonly List<string> _failures = new List<string>();
        private int _errorsLogged;

        public void Configure(GameController controller, string reportPath, string screenshotDir)
        {
            _ctl = controller;
            _ctl.SlotName = "playtest";
            _reportPath = string.IsNullOrEmpty(reportPath) ? Path.Combine(Application.persistentDataPath, "play-test.txt") : reportPath;
            _screenshotDir = screenshotDir;
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            _errorsLogged++;
            if (_failures.Count < 20) _failures.Add($"log {type}: {condition}");
        }

        private IEnumerator Run()
        {
            yield return Wait(6f); // splash "Made with Unity" (licença Personal) termina com fade
            yield return Shot("00-menu");

            _ctl.NewGame("Play Test Sistemas", "Ana Teste");
            Check(_ctl.Simulation != null, "campanha criada");
            if (_ctl.Simulation == null) { Finish(); yield break; }
            var sim = _ctl.Simulation;
            Check(sim.State.Candidates.Count > 0, "candidatos disponíveis");
            if (sim.State.Candidates.Count > 0)
            {
                var first = sim.State.Candidates.Find(c => !c.IsIntern) ?? sim.State.Candidates[0];
                int id = first.Id;
                Check(_ctl.Run(() => sim.Execute(new HireCandidateCommand(id))), "contratação pela HUD");
            }
            Check(sim.State.Employees.Count == 2, "equipe com 2 pessoas");

            _ctl.SetSpeed(3);
            yield return WaitUntilWorkHours(sim, 40f);
            _ctl.SetSpeed(1);
            yield return Wait(4f); // tempo para os avatares chegarem às mesas
            yield return Shot("01-escritorio");
            int seated = CountActiveAvatars();
            Check(seated >= 1, $"avatares em cena ({seated})");

            var panels = new[] { HudPanel.Backlog, HudPanel.Team, HudPanel.Office, HudPanel.Clients, HudPanel.Fiscal, HudPanel.Finance };
            for (int i = 0; i < panels.Length; i++)
            {
                _ctl.Hud.Open(panels[i]);
                yield return Wait(0.6f);
                yield return Shot($"0{i + 2}-painel-{panels[i].ToString().ToLowerInvariant()}");
            }
            _ctl.Hud.Open(HudPanel.None);

            long before = sim.State.NowMinutes;
            _ctl.SetSpeed(3);
            yield return Wait(8f);
            Check(sim.State.NowMinutes > before, "o relógio avança na velocidade 4×");

            bool upgraded = _ctl.Run(() => sim.Execute(new UpgradeOfficeCommand()));
            Check(upgraded && sim.State.OfficeTier == 1, "mudança de escritório");
            _ctl.SetSpeed(3);
            yield return WaitUntilWorkHours(sim, 40f);
            _ctl.SetSpeed(1);
            yield return Wait(4f);
            Check(_ctl.Layout != null && _ctl.Layout.Seats.Count == sim.OfficeCapacity, "escritório reconstruído com mesas = capacidade");
            yield return Shot("08-sala-comercial");

            // Produtos e investimentos. Só para o teste: o MVP é dado como pronto e o caixa é reforçado,
            // para exercitar os comandos pela HUD sem esperar semanas de jogo.
            _ctl.SetSpeed(0);
            sim.State.Product.IsMarketReady = true;
            sim.State.CashCents = Math.Max(sim.State.CashCents, 200_000_00);
            Check(_ctl.Run(() => sim.Execute(new StartProductLineCommand("linha.nfce"))), "início de linha de produto");
            Check(ProductLines.IsInDevelopment(sim.State, "linha.nfce"), "linha em desenvolvimento no backlog");
            Check(_ctl.Run(() => sim.Execute(new SetAdBudgetCommand(2))) && Commercial.AdLeadsPerDay(sim.Config, sim.State.AdBudgetLevel) > 0, "verba de anúncios");
            Check(_ctl.Run(() => sim.Execute(new SetAccountantPartnershipCommand(true))), "parceria com contadores");
            Check(_ctl.Run(() => sim.Execute(new RegisterFairCommand("feira.industria"))) && sim.State.FairRegistrations.Count == 1, "inscrição em feira");
            sim.State.Reputation = Math.Max(sim.State.Reputation, 30);
            Check(_ctl.Run(() => sim.Execute(new SetPlanOfferedCommand("plano.empresarial", true))), "plano Empresarial à venda");
            Check(_ctl.Run(() => sim.Execute(new SetPlanOfferedCommand("plano.basico", false))), "plano Básico retirado");
            Check(_ctl.Run(() => sim.Execute(new TrainEmployeeCommand(sim.State.Employees[0].Id))), "treinamento");
            Check(_ctl.Run(() => sim.Execute(new UpgradeInfraCommand())) && sim.State.InfraLevel == 1, "upgrade de infraestrutura");
            _ctl.Hud.Open(HudPanel.Products);
            yield return Wait(0.6f);
            yield return Shot("10-painel-produtos");
            _ctl.Hud.Open(HudPanel.Investments);
            yield return Wait(0.6f);
            yield return Shot("11-painel-investimentos");
            _ctl.Hud.Open(HudPanel.None);

            // Alavancas do começo de jogo (save v5).
            Check(_ctl.Run(() => sim.Execute(new SetFounderFocusCommand(FounderFocus.Support))) && sim.State.FounderFocus == FounderFocus.Support, "foco do fundador em suporte");
            Check(_ctl.Run(() => sim.Execute(new SetSignupLimitCommand(5))) && sim.State.MonthlySignupLimit == 5, "limite de vendas");
            var intern = sim.State.Candidates.Find(c => c.IsIntern);
            Check(intern != null, "candidato a estágio disponível");
            if (intern != null)
                Check(_ctl.Run(() => sim.Execute(new HireCandidateCommand(intern.Id))) && sim.State.Employees.Exists(e => e.IsIntern), "contratação de estagiário");
            var toOutsource = sim.State.Tasks.Find(t => t.Status != TaskStatus.Done && !t.MakesProductMarketReady && t.OutsourcedUntilMinutes == 0)
                              ?? Backlog.Add(sim.State, sim.Events, sim.Now, BacklogGenerationSystem.BugId, TaskKind.Bug, 300);
            int outsourcedId = toOutsource.Id;
            Check(_ctl.Run(() => sim.Execute(new OutsourceTaskCommand(outsourcedId))) && toOutsource.OutsourcedUntilMinutes > 0, "tarefa terceirizada para freelancer");
            long loan = FinanceSystem.LoanLimitCents(sim.Config, sim.State) / 2 / 100_000 * 100_000;
            Check(_ctl.Run(() => sim.Execute(new TakeLoanCommand(loan))) && sim.State.LoanInstallmentsLeft == sim.Config.LoanInstallments, "empréstimo");
            var leverPanels = new[] { HudPanel.Team, HudPanel.Clients, HudPanel.Backlog, HudPanel.Finance };
            for (int i = 0; i < leverPanels.Length; i++)
            {
                _ctl.Hud.Open(leverPanels[i]);
                yield return Wait(0.6f);
                yield return Shot($"{12 + i}-alavancas-{leverPanels[i].ToString().ToLowerInvariant()}");
            }
            _ctl.Hud.Open(HudPanel.None);

            // Projetos de operação (save v6). Um começa pela HUD; outro é dado como pronto, para o relatório
            // de retorno ter o que mostrar sem semanas de jogo.
            Check(_ctl.Run(() => sim.Execute(new StartOperationProjectCommand("ops.base_conhecimento")))
                  && Operations.IsInDevelopment(sim.State, "ops.base_conhecimento"), "projeto de operação no backlog");
            Operations.Complete(sim.State, "ops.testes_automatizados");
            Operations.Record(sim.State, bugs: 1.5, points: 450);
            Check(Operations.Effects(sim.Config, sim.State).BugFactor < 1, "efeito do projeto concluído");
            // Pessoas (save v8): papel, benefício e um salário defasado, para o painel mostrar moral e reajuste.
            var hire = sim.State.Employees.Find(e => !e.IsFounder && !e.IsIntern);
            Check(_ctl.Run(() => sim.Execute(new SetEmployeeRoleCommand(hire.Id, EmployeeRole.Support))) && hire.Role == EmployeeRole.Support, "troca de papel");
            Check(_ctl.Run(() => sim.Execute(new SetBenefitCommand("benef.plano_saude", true))) && sim.State.Benefits.Count == 1, "benefício ligado");
            sim.State.CashCents = Math.Max(sim.State.CashCents, 200_000_00);
            hire.MonthlySalaryCents = People.MarketSalaryCents(sim.Config, hire.Skill, hire.Role) * 7 / 10;
            var seller = new CandidateState { Id = sim.State.AllocateId(), Name = "Vera Teste", Skill = 70, Role = EmployeeRole.Sales, MonthlySalaryCents = 5_600_00, ExpiresAtMinutes = long.MaxValue };
            sim.State.Candidates.Add(seller);
            Check(_ctl.Run(() => sim.Execute(new HireCandidateCommand(seller.Id))) && People.SalesLeadsPerDay(sim.Config, sim.State, sim.Now) > 0, "vendedor traz interessados");
            // Três semanas com os canais ligados, para o painel Comercial ter clientes, gasto e CAC reais.
            _ctl.SetSpeed(0);
            sim.AdvanceDays(21);
            Check(sim.State.Clients.Count > 0 && sim.State.Clients.TrueForAll(c => c.PlanId != "plano.basico"), $"clientes só dos planos à venda ({sim.State.Clients.Count})");
            var adStats = Commercial.FindStats(sim.State, Commercial.Ads);
            Check(adStats != null && adStats.SpentTotalCents > 0, "gasto de anúncios atribuído ao canal");
            var fronts = new[] { GameHud.InvestFront.Operations, GameHud.InvestFront.Commercial, GameHud.InvestFront.People };
            for (int i = 0; i < fronts.Length; i++)
            {
                _ctl.Hud.OpenInvestments(fronts[i]);
                yield return Wait(0.6f);
                yield return Shot($"{16 + i}-investir-{fronts[i].ToString().ToLowerInvariant()}");
                if (fronts[i] == GameHud.InvestFront.People)
                {
                    _ctl.Hud.ScrollPanelTo(1f);
                    yield return Wait(0.3f);
                    yield return Shot("18b-investir-people-fim");
                    _ctl.Hud.ScrollPanelTo(0f);
                    continue;
                }
                if (fronts[i] != GameHud.InvestFront.Commercial) continue;
                // A frente Comercial é longa: fotografa o meio e o fim.
                _ctl.Hud.ScrollPanelTo(0.5f);
                yield return Wait(0.3f);
                yield return Shot("17b-investir-commercial-meio");
                _ctl.Hud.ScrollPanelTo(1f);
                yield return Wait(0.3f);
                yield return Shot("17c-investir-commercial-fim");
                _ctl.Hud.ScrollPanelTo(0f);
            }
            Check(hire.Morale < sim.Config.MoraleAtHiring, $"salário defasado derruba a moral ({hire.Morale:0})");
            Check(_ctl.Run(() => sim.Execute(new AdjustSalaryCommand(hire.Id))) && Math.Abs(People.SalaryGap(sim.Config, hire)) < 1e-9, "reajuste salarial");
            _ctl.Hud.Open(HudPanel.None);
            _ctl.Hud.OpenRolePicker(hire.Id);
            yield return Wait(0.6f);
            yield return Shot("19-equipe-papeis");
            _ctl.Hud.Open(HudPanel.Clients);
            yield return Wait(0.6f);
            yield return Shot("20-clientes-segmento-plano");
            _ctl.Hud.Open(HudPanel.None);

            // Metas e investidor (save v9). A carteira é completada só para o teste, para a rodada abrir.
            _ctl.Hud.Open(HudPanel.Goals);
            yield return Wait(0.6f);
            yield return Shot("21-metas");
            while (sim.State.Clients.Count < Investors.Find(sim.Config, "rodada.anjo").RequiredClients)
                sim.State.Clients.Add(new ClientState { Id = sim.State.AllocateId(), Name = "Cliente Teste", MonthlyFeeCents = 400_00, SignedAtMinutes = sim.State.NowMinutes, PlanId = "plano.empresarial", SegmentId = sim.State.Clients.Count > 0 ? sim.State.Clients[0].SegmentId : sim.Config.ClientSegments[0].Id });
            long cashBefore = sim.State.CashCents;
            Check(_ctl.Run(() => sim.Execute(new AcceptInvestmentCommand("rodada.anjo"))) && sim.State.CashCents > cashBefore && Investors.IsActive(sim.State), "investimento anjo aceito");
            sim.State.Investor.Pressure = sim.Config.InvestorMissesToOust - 1;
            sim.State.Investor.ResponseUntilMinutes = sim.State.NowMinutes + 20L * GameTime.MinutesPerDay;
            yield return Wait(0.6f);
            yield return Shot("22-metas-exigencia");
            _ctl.Hud.ScrollPanelTo(1f);
            yield return Wait(0.3f);
            yield return Shot("22b-metas-rodadas");
            Check(_ctl.Run(() => sim.Execute(new RespondToInvestorCommand(false))) && !Investors.AwaitsResponse(sim.State), "resposta à exigência");
            _ctl.Hud.Open(HudPanel.None);

            long savedAt = sim.State.NowMinutes;
            // As três semanas acima podem concluir o projeto: a checagem compara com o estado salvo.
            var savedProjects = string.Join(",", sim.State.CompletedProjects);
            bool projectInDevelopment = Operations.IsInDevelopment(sim.State, "ops.base_conhecimento");
            Check(projectInDevelopment || Operations.IsDone(sim.State, "ops.base_conhecimento"), $"projeto de operação {(projectInDevelopment ? "em andamento" : "concluído")} após três semanas");
            _ctl.SetSpeed(0);
            _ctl.SaveGame();
            _ctl.ReturnToMenu(save: false);
            yield return Wait(0.5f);
            Check(_ctl.Simulation == null, "voltou ao menu");
            _ctl.ContinueGame();
            Check(_ctl.Simulation != null && _ctl.Simulation.State.NowMinutes == savedAt, "carregou o save no mesmo instante");
            Check(_ctl.Simulation != null && _ctl.Simulation.State.OfficeTier == 1, "save preserva o escritório");
            Check(_ctl.Simulation != null && _ctl.Simulation.State.InfraLevel == 1 && _ctl.Simulation.State.AdBudgetLevel == 2
                  && _ctl.Simulation.State.AccountantPartnership && _ctl.Simulation.State.FairRegistrations.Count == 1
                  && _ctl.Simulation.State.OfferedPlans.Contains("plano.empresarial") && !_ctl.Simulation.State.OfferedPlans.Contains("plano.basico"),
                "save preserva infraestrutura, canais, feira e planos");
            var loaded = _ctl.Simulation?.State;
            Check(loaded != null && loaded.FounderFocus == FounderFocus.Support && loaded.MonthlySignupLimit == 5
                  && loaded.LoanInstallmentsLeft > 0 && loaded.Employees.Exists(e => e.IsIntern)
                  && loaded.Tasks.Exists(t => t.Id == outsourcedId && t.OutsourcedUntilMinutes > 0),
                "save preserva foco, limite, estagiário, freela e empréstimo");
            Check(loaded != null && loaded.CompletedProjects.Contains("ops.testes_automatizados")
                  && string.Join(",", loaded.CompletedProjects) == savedProjects
                  && Operations.IsInDevelopment(loaded, "ops.base_conhecimento") == projectInDevelopment && loaded.Operations.Total.PointsSaved >= 450,
                "save preserva projetos de operação e relatório");
            Check(loaded != null && loaded.Benefits.Contains("benef.plano_saude")
                  && loaded.Employees.Exists(e => e.Id == hire.Id && e.Role == EmployeeRole.Support && Math.Abs(e.Morale - hire.Morale) < 1e-9)
                  && loaded.Employees.Exists(e => e.Role == EmployeeRole.Sales),
                "save preserva papéis, moral e benefícios");
            Check(loaded != null && Investors.IsActive(loaded) && loaded.Investor.Pressure == sim.Config.InvestorMissesToOust - 1
                  && loaded.Investor.GoalEndsAtMinutes == sim.State.Investor.GoalEndsAtMinutes && loaded.CompletedGoals.Count == sim.State.CompletedGoals.Count,
                "save preserva investidor e metas");
            yield return Wait(1f);

            _ctl.TogglePauseMenu();
            yield return Wait(0.4f);
            yield return Shot("09-pausa");
            _ctl.TogglePauseMenu();

            // Fim de jogo pelo investidor: a última meta fica impossível e o trimestre vira.
            var last = _ctl.Simulation;
            last.State.CashCents = Math.Max(last.State.CashCents, 2_000_000_00);
            last.State.Investor.GoalRevenueCents = long.MaxValue / 4;
            last.AdvanceDays(190);
            yield return Wait(0.6f);
            Check(last.IsGameOver && last.State.IsFounderOusted && !last.State.IsBankrupt, "o fundador perde o comando após metas descumpridas");
            yield return Shot("23-perda-do-comando");
            Finish();
        }

        private IEnumerator WaitUntilWorkHours(Simulation sim, float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (Time.unscaledTime < end)
            {
                var now = sim.Now;
                if (!now.IsWeekend && now.Hour >= sim.Config.WorkStartHour + 1 && now.Hour < sim.Config.WorkEndHour - 2) yield break;
                yield return null;
            }
            Check(false, "chegou ao horário comercial dentro do tempo limite");
        }

        private int CountActiveAvatars()
        {
            int n = 0;
            foreach (var a in _ctl.Employees.GetComponentsInChildren<EmployeeAvatar>())
            {
                var r = a.GetComponentInChildren<Renderer>();
                if (r != null && r.enabled) n++;
            }
            return n;
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string fontProblem = _ctl.Hud.FindFontProblem();
            Check(fontProblem == null, $"fonte do projeto em {name}{(fontProblem == null ? string.Empty : ": " + fontProblem)}");
            if (string.IsNullOrEmpty(_screenshotDir)) yield break;
            try
            {
                Directory.CreateDirectory(_screenshotDir);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(_screenshotDir, name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
                _steps.Add("captura " + name);
            }
            catch (Exception ex)
            {
                _failures.Add($"captura {name}: {ex.Message}");
            }
        }

        private void Check(bool ok, string what)
        {
            _steps.Add((ok ? "OK   " : "FALHA ") + what);
            if (!ok) _failures.Add(what);
            Debug.Log($"[PlayTest] {(ok ? "OK" : "FALHA")}: {what}");
        }

        private void Finish()
        {
            bool passed = _failures.Count == 0 && _errorsLogged == 0;
            var sb = new StringBuilder();
            sb.AppendLine($"play-test {(passed ? "PASSOU" : "FALHOU")}");
            sb.AppendLine($"erros no log: {_errorsLogged}");
            foreach (var s in _steps) sb.AppendLine(s);
            if (_failures.Count > 0)
            {
                sb.AppendLine("falhas:");
                foreach (var f in _failures) sb.AppendLine("  " + f);
            }
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(_reportPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_reportPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayTest] Falha ao gravar relatório: {ex}");
            }
            Debug.Log($"[PlayTest] {(passed ? "PASSOU" : "FALHOU")} · relatório em {_reportPath}");
            Application.Quit(passed ? 0 : 1);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
