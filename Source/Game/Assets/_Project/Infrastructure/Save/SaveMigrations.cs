using System;
using Game.Core.State;
using Newtonsoft.Json.Linq;

namespace Game.Infrastructure.Save
{
    /// <summary>
    /// Migrações de esquema sobre o JSON bruto. Cada uma leva N a N+1 e precisa de um teste com um
    /// arquivo real do esquema N. Nunca altere uma migração já publicada: crie a próxima.
    /// </summary>
    public static class SaveMigrations
    {
        public static void RegisterAll(JsonSaveSerializer serializer)
        {
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));
            serializer.RegisterMigration(1, V1ToV2);
            serializer.RegisterMigration(2, V2ToV3);
            serializer.RegisterMigration(3, V3ToV4);
            serializer.RegisterMigration(4, V4ToV5);
            serializer.RegisterMigration(5, V5ToV6);
            serializer.RegisterMigration(6, V6ToV7);
            serializer.RegisterMigration(7, V7ToV8);
            serializer.RegisterMigration(8, V8ToV9);
        }

        /// <summary>
        /// v1 → v2: clientes ganham satisfação inicial; tarefas ganham prioridade padrão do tipo e
        /// origem; o estado ganha Notas Técnicas (vazio), agenda do fisco (não agendada) e contador de churn.
        /// </summary>
        public static void V1ToV2(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v1 sem estado.");

            if (state["Clients"] is JArray clients)
            {
                foreach (var c in clients)
                {
                    if (c is JObject client && client["Satisfaction"] == null)
                        client["Satisfaction"] = ClientDefaults.InitialSatisfaction;
                }
            }

            if (state["Tasks"] is JArray tasks)
            {
                foreach (var t in tasks)
                {
                    if (!(t is JObject task)) continue;
                    if (task["Priority"] == null) task["Priority"] = TaskState.DefaultPriority(ParseKind(task["Kind"]));
                    if (task["IsClientRequest"] == null) task["IsClientRequest"] = false;
                    if (task["CreatedAtMinutes"] == null) task["CreatedAtMinutes"] = 0;
                }
            }

            if (state["TechnicalNotes"] == null) state["TechnicalNotes"] = new JArray();
            if (state["NextTechnicalNoteAtMinutes"] == null) state["NextTechnicalNoteAtMinutes"] = 0;
            if (state["ChurnedClientsTotal"] == null) state["ChurnedClientsTotal"] = 0;
        }

        /// <summary>
        /// v2 → v3: escritório (garagem), candidatos (vazio: a próxima leva chega na segunda-feira),
        /// data de contratação dos funcionários, data de conclusão e cliente de origem das tarefas.
        /// Tarefas já concluídas recebem a data atual como conclusão, para entrarem na poda normal.
        /// </summary>
        public static void V2ToV3(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v2 sem estado.");
            long now = state["NowMinutes"]?.Value<long>() ?? 0;

            if (state["OfficeTier"] == null) state["OfficeTier"] = 0;
            if (state["Candidates"] == null) state["Candidates"] = new JArray();

            if (state["Employees"] is JArray employees)
                foreach (var e in employees)
                    if (e is JObject employee && employee["HiredAtMinutes"] == null) employee["HiredAtMinutes"] = 0;

            if (state["Tasks"] is JArray tasks)
            {
                foreach (var t in tasks)
                {
                    if (!(t is JObject task)) continue;
                    if (task["ClientId"] == null) task["ClientId"] = 0;
                    if (task["CompletedAtMinutes"] == null)
                    {
                        bool done = string.Equals(task["Status"]?.ToString(), "Done", StringComparison.OrdinalIgnoreCase)
                                    || (task["Status"]?.Type == JTokenType.Integer && task["Status"].Value<int>() == (int)TaskStatus.Done);
                        task["CompletedAtMinutes"] = done ? now : 0;
                    }
                }
            }
        }

        /// <summary>
        /// v3 → v4: infraestrutura no nível inicial, sem campanha de marketing, funcionários nunca treinados
        /// e clientes sem módulos adicionais (a mensalidade gravada já é a correta).
        /// </summary>
        public static void V3ToV4(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v3 sem estado.");

            if (state["InfraLevel"] == null) state["InfraLevel"] = 0;
            if (state["MarketingCampaignId"] == null) state["MarketingCampaignId"] = string.Empty;
            if (state["MarketingEndsAtMinutes"] == null) state["MarketingEndsAtMinutes"] = 0;

            if (state["Employees"] is JArray employees)
                foreach (var e in employees)
                    if (e is JObject employee && employee["LastTrainedAtMinutes"] == null) employee["LastTrainedAtMinutes"] = EmployeeState.NeverTrained;

            if (state["Clients"] is JArray clients)
                foreach (var c in clients)
                    if (c is JObject client && client["AddOns"] == null) client["AddOns"] = new JArray();
        }
        /// <summary>
        /// v4 → v5: fundador desenvolvendo, sem limite de vendas nem lista de espera, sem empréstimo,
        /// ninguém estagiário e nenhuma tarefa terceirizada.
        /// </summary>
        public static void V4ToV5(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v4 sem estado.");

            if (state["FounderFocus"] == null) state["FounderFocus"] = FounderFocus.Development.ToString();
            foreach (var key in new[] { "MonthlySignupLimit", "SignupsThisMonth", "WaitlistCount", "WaitlistLostAccumulator",
                                        "LoanBalanceCents", "LoanInstallmentCents", "LoanInstallmentsLeft" })
                if (state[key] == null) state[key] = 0;

            if (state["Employees"] is JArray employees)
                foreach (var e in employees)
                {
                    if (!(e is JObject employee)) continue;
                    if (employee["IsIntern"] == null) employee["IsIntern"] = false;
                    if (employee["ContractEndsAtMinutes"] == null) employee["ContractEndsAtMinutes"] = 0;
                }

            if (state["Candidates"] is JArray candidates)
                foreach (var c in candidates)
                    if (c is JObject candidate && candidate["IsIntern"] == null) candidate["IsIntern"] = false;

            if (state["Tasks"] is JArray tasks)
                foreach (var t in tasks)
                    if (t is JObject task && task["OutsourcedUntilMinutes"] == null) task["OutsourcedUntilMinutes"] = 0;
        }

        /// <summary>v5 → v6: nenhum projeto de operação concluído e relatório zerado.</summary>
        public static void V5ToV6(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v5 sem estado.");
            if (state["CompletedProjects"] == null) state["CompletedProjects"] = new JArray();
            if (state["Operations"] == null)
                state["Operations"] = JObject.FromObject(new OperationsReport());
        }

        /// <summary>
        /// v6 → v7: clientes ganham segmento, plano e canal padrão (a mensalidade não muda); passam a ser oferecidos
        /// os planos do início de jogo; a fila de espera vira lista. A campanha única em andamento vira os contatos
        /// de uma feira até a mesma data, para não perder o que já foi pago.
        /// </summary>
        public static void V6ToV7(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v6 sem estado.");
            long now = state["NowMinutes"]?.Value<long>() ?? 0;

            int clientCount = 0;
            if (state["Clients"] is JArray clients)
                foreach (var c in clients)
                {
                    if (!(c is JObject client)) continue;
                    clientCount++;
                    if (client["SegmentId"] == null) client["SegmentId"] = "seg.varejo";
                    if (client["PlanId"] == null) client["PlanId"] = "plano.pro";
                    if (client["ChannelId"] == null) client["ChannelId"] = "canal.organico";
                }

            if (state["OfferedPlans"] == null) state["OfferedPlans"] = new JArray("plano.basico", "plano.pro");
            if (state["AdBudgetLevel"] == null) state["AdBudgetLevel"] = 0;
            if (state["AccountantPartnership"] == null) state["AccountantPartnership"] = false;
            if (state["MarketingAccruedCents"] == null) state["MarketingAccruedCents"] = 0;

            if (state["ChannelStats"] == null)
            {
                var stats = new JArray();
                if (clientCount > 0)
                    stats.Add(new JObject { ["ChannelId"] = "canal.organico", ["ClientsTotal"] = clientCount });
                state["ChannelStats"] = stats;
            }

            if (state["Waitlist"] == null)
            {
                var waitlist = new JArray();
                int waiting = state["WaitlistCount"]?.Value<int>() ?? 0;
                for (int i = 0; i < waiting; i++)
                    waitlist.Add(new JObject { ["ChannelId"] = "canal.organico", ["SegmentId"] = "seg.varejo", ["PlanId"] = "plano.pro" });
                state["Waitlist"] = waitlist;
            }
            state.Remove("WaitlistCount");

            if (state["FairRegistrations"] == null)
            {
                var fairs = new JArray();
                long endsAt = state["MarketingEndsAtMinutes"]?.Value<long>() ?? 0;
                if (!string.IsNullOrEmpty(state["MarketingCampaignId"]?.Value<string>()) && endsAt > now)
                    fairs.Add(new JObject { ["FairId"] = "feira.varejo", ["StartsAtMinutes"] = now, ["EndsAtMinutes"] = endsAt });
                state["FairRegistrations"] = fairs;
            }
            state.Remove("MarketingCampaignId");
            state.Remove("MarketingEndsAtMinutes");
        }

        /// <summary>v7 → v8: a equipe e os candidatos viram desenvolvedores com moral neutra (rendem o mesmo de antes), sem benefícios.</summary>
        public static void V7ToV8(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v7 sem estado.");
            foreach (string list in new[] { "Employees", "Candidates" })
            {
                if (!(state[list] is JArray people)) continue;
                foreach (var p in people)
                {
                    if (!(p is JObject person)) continue;
                    if (person["Role"] == null) person["Role"] = nameof(EmployeeRole.Developer);
                    if (list != "Employees") continue;
                    if (person["RoleSinceMinutes"] == null) person["RoleSinceMinutes"] = 0;
                    if (person["Morale"] == null) person["Morale"] = EmployeeState.DefaultMorale;
                }
            }
            if (state["Benefits"] == null) state["Benefits"] = new JArray();
            if (state["BenefitsAccruedCents"] == null) state["BenefitsAccruedCents"] = 0;
        }

        /// <summary>v8 → v9: sem investidor e nenhuma meta de fase registrada (as já alcançadas são reconhecidas no dia seguinte).</summary>
        public static void V8ToV9(JObject root)
        {
            if (!(root["State"] is JObject state)) throw new Core.Save.SaveFormatException("Save v8 sem estado.");
            if (state["Investor"] == null) state["Investor"] = JObject.FromObject(new InvestorState());
            if (state["IsFounderOusted"] == null) state["IsFounderOusted"] = false;
            if (state["CompletedGoals"] == null) state["CompletedGoals"] = new JArray();
        }

        /// <summary>O enum é gravado como texto (StringEnumConverter), mas aceita número por robustez.</summary>
        private static TaskKind ParseKind(JToken token)
        {
            if (token == null) return TaskKind.Feature;
            if (token.Type == JTokenType.Integer)
            {
                int value = token.Value<int>();
                return Enum.IsDefined(typeof(TaskKind), value) ? (TaskKind)value : TaskKind.Feature;
            }
            return Enum.TryParse(token.Value<string>(), ignoreCase: true, out TaskKind kind) ? kind : TaskKind.Feature;
        }
    }
}
