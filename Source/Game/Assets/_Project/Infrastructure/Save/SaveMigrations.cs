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
