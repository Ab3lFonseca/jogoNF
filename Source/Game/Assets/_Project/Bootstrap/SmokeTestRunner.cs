using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Game.Core.Events;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.Bootstrap
{
    /// <summary>
    /// Smoke test executado pelo próprio executável (--smoke-test). Exercita, fora do editor,
    /// o caminho real: nova campanha → simulação → save em disco → load → continuidade exata.
    /// Grava um relatório JSON e devolve o código de saída do processo (0 aprovado, 1 reprovado).
    /// </summary>
    public static class SmokeTestRunner
    {
        [Serializable]
        public sealed class Report
        {
            public bool passed;
            public string failure = string.Empty;
            public string buildId = string.Empty;
            public string version = string.Empty;
            public string unityVersion = string.Empty;
            public string platform = string.Empty;
            public string saveDirectory = string.Empty;
            public long durationMs;
            public List<string> steps = new List<string>();
        }

        public static int Run(string reportPath)
        {
            var report = new Report();
            var stopwatch = Stopwatch.StartNew();
            string saveDir = Path.Combine(Application.persistentDataPath, "smoke-test");

            try
            {
                var info = BuildInfo.Load();
                report.buildId = info.buildId;
                report.version = info.version;
                report.unityVersion = Application.unityVersion;
                report.platform = Application.platform.ToString();
                report.saveDirectory = saveDir;
                Step(report, $"build_info lido: {info.buildId} ({info.configuration})");

                if (Directory.Exists(saveDir)) Directory.Delete(saveDir, recursive: true);

                var logger = new UnitySimulationLogger();
                var session = new GameSession(saveDir, info.version, logger);

                session.NewCampaign(20270104UL, "Fiscal Tech Smoke", "Fundador");
                Require(session.Simulation.State.Employees.Count == 1, "Nova campanha deveria começar só com o fundador.");
                Step(report, "nova campanha criada");

                bool marketReady = false;
                int clientsSigned = 0;
                session.Simulation.Events.Subscribe<ProductBecameMarketReady>(_ => marketReady = true);
                session.Simulation.Events.Subscribe<ClientSigned>(_ => clientsSigned++);
                session.Simulation.AdvanceDays(120);
                Require(marketReady, "O MVP deveria ficar pronto em 120 dias.");
                Require(clientsSigned > 0, "Deveria haver clientes após o MVP.");
                Step(report, $"120 dias simulados: produto v{session.Simulation.State.Product.Version}, {clientsSigned} clientes, caixa {session.Simulation.State.CashCents / 100.0:0.00}");

                int notesPublished = 0;
                session.Simulation.Events.Subscribe<TechnicalNotePublished>(_ => notesPublished++);
                session.Simulation.AdvanceDays(180);
                var st = session.Simulation.State;
                Require(notesPublished > 0 && st.TechnicalNotes.Count > 0, "Em 300 dias o fisco deveria ter publicado ao menos uma Nota Técnica.");
                Require(st.Tasks.Exists(t => t.Kind == Game.Core.State.TaskKind.Bug), "Deveria haver bugs no backlog depois do lançamento.");
                Step(report, $"300 dias simulados: {st.TechnicalNotes.Count} NT(s), {st.Clients.Count} clientes, {st.ChurnedClientsTotal} cancelamentos, reputação {st.Reputation}");

                session.Save("slot-smoke");
                Require(File.Exists(session.SlotPath("slot-smoke")), "Arquivo de save não foi criado.");
                string beforeLoad = session.Snapshot();
                Step(report, $"save gravado: {session.SlotPath("slot-smoke")}");

                var reloaded = new GameSession(saveDir, info.version, logger);
                reloaded.Load("slot-smoke");
                Require(reloaded.Snapshot() == beforeLoad, "Estado carregado difere do estado salvo.");
                Step(report, "save carregado: estado idêntico");

                session.Simulation.AdvanceDays(30);
                reloaded.Simulation.AdvanceDays(30);
                Require(reloaded.Snapshot() == session.Snapshot(), "Partida carregada divergiu da partida contínua após 30 dias.");
                Step(report, "continuidade após load: idêntica por 30 dias");

                report.passed = true;
            }
            catch (Exception ex)
            {
                report.passed = false;
                report.failure = ex.GetType().Name + ": " + ex.Message;
                Debug.LogError($"[SmokeTest] REPROVADO: {ex}");
            }

            report.durationMs = stopwatch.ElapsedMilliseconds;
            WriteReport(report, reportPath);
            Debug.Log($"[SmokeTest] {(report.passed ? "APROVADO" : "REPROVADO")} em {report.durationMs} ms.");
            return report.passed ? 0 : 1;
        }

        private static void Step(Report report, string message)
        {
            report.steps.Add(message);
            Debug.Log("[SmokeTest] " + message);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void WriteReport(Report report, string reportPath)
        {
            if (string.IsNullOrWhiteSpace(reportPath))
                reportPath = Path.Combine(Application.persistentDataPath, "smoke-report.json");
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(reportPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, prettyPrint: true));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SmokeTest] Não foi possível gravar o relatório em {reportPath}: {ex.Message}");
            }
        }
    }
}
