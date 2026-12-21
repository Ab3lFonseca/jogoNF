using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Save;
using Game.Core.State;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Game.Infrastructure.Save
{
    /// <summary>
    /// Converte <see cref="SaveGame"/> de e para JSON, aplicando as migrações de esquema
    /// em sequência (v1 → v2 → …). Sem TypeNameHandling, para que um arquivo de save
    /// adulterado não instancie tipos arbitrários.
    /// </summary>
    public sealed class JsonSaveSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            TypeNameHandling = TypeNameHandling.None,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
            Culture = CultureInfo.InvariantCulture,
            FloatFormatHandling = FloatFormatHandling.String,
            Converters = { new StringEnumConverter() },
        };

        /// <summary>Migração de um esquema N para N+1, sobre o JSON bruto.</summary>
        public delegate void Migration(JObject root);

        private readonly Dictionary<int, Migration> _migrations = new Dictionary<int, Migration>();

        /// <summary>Cria o serializador com as migrações oficiais do jogo já registradas.</summary>
        public JsonSaveSerializer() : this(registerBuiltInMigrations: true) { }

        /// <param name="registerBuiltInMigrations">false só em testes do mecanismo de migração.</param>
        public JsonSaveSerializer(bool registerBuiltInMigrations)
        {
            if (registerBuiltInMigrations) SaveMigrations.RegisterAll(this);
        }

        /// <summary>Registra a migração que leva o esquema <paramref name="fromVersion"/> a fromVersion + 1.</summary>
        public void RegisterMigration(int fromVersion, Migration migration)
        {
            if (fromVersion < 1 || fromVersion >= SaveGame.CurrentSchemaVersion)
                throw new ArgumentOutOfRangeException(nameof(fromVersion));
            _migrations[fromVersion] = migration ?? throw new ArgumentNullException(nameof(migration));
        }

        public string Serialize(SaveGame save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            if (save.State == null) throw new ArgumentException("SaveGame sem estado.", nameof(save));
            save.SchemaVersion = SaveGame.CurrentSchemaVersion;
            return JsonConvert.SerializeObject(save, Settings);
        }

        public SaveGame Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new SaveFormatException("Arquivo de save vazio.");

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException ex)
            {
                throw new SaveFormatException("Arquivo de save corrompido (JSON inválido).", ex);
            }

            var versionToken = root["SchemaVersion"];
            if (versionToken == null || versionToken.Type != JTokenType.Integer)
                throw new SaveFormatException("Save sem SchemaVersion.");

            int version = versionToken.Value<int>();
            if (version > SaveGame.CurrentSchemaVersion)
                throw new SaveFormatException($"Save gravado por uma versão mais nova do jogo (esquema {version}, suportado até {SaveGame.CurrentSchemaVersion}).");
            if (version < 1) throw new SaveFormatException($"SchemaVersion inválido: {version}.");

            while (version < SaveGame.CurrentSchemaVersion)
            {
                if (!_migrations.TryGetValue(version, out var migrate))
                    throw new SaveFormatException($"Sem migração registrada do esquema {version} para {version + 1}.");
                migrate(root);
                version++;
                root["SchemaVersion"] = version;
            }

            SaveGame save;
            try
            {
                save = root.ToObject<SaveGame>(JsonSerializer.Create(Settings));
            }
            catch (JsonException ex)
            {
                throw new SaveFormatException("Conteúdo do save incompatível com o formato atual.", ex);
            }

            Validate(save);
            return save;
        }

        private static void Validate(SaveGame save)
        {
            if (save?.State == null) throw new SaveFormatException("Save sem estado de jogo.");
            var s = save.State;
            if (s.NowMinutes < 0) throw new SaveFormatException("Tempo de jogo negativo.");
            if (s.RngState == 0) throw new SaveFormatException("Estado do gerador aleatório inválido.");
            if (s.Employees == null || s.Tasks == null || s.Clients == null || s.Product == null || s.TechnicalNotes == null || s.Candidates == null)
                throw new SaveFormatException("Coleções obrigatórias ausentes no save.");
            if (s.Reputation < 0 || s.Reputation > 100) throw new SaveFormatException("Reputação fora de 0–100.");
            if (s.OfficeTier < 0) throw new SaveFormatException("Nível de escritório inválido.");
            if (s.InfraLevel < 0) throw new SaveFormatException("Nível de infraestrutura inválido.");
            if (s.MonthlySignupLimit < 0 || s.SignupsThisMonth < 0 || s.Waitlist == null || s.Waitlist.Contains(null) || s.WaitlistLostAccumulator < 0)
                throw new SaveFormatException("Limite de vendas ou lista de espera inválidos.");
            if (s.LoanBalanceCents < 0 || s.LoanInstallmentCents < 0 || s.LoanInstallmentsLeft < 0
                || (s.LoanInstallmentsLeft == 0) != (s.LoanBalanceCents == 0))
                throw new SaveFormatException("Empréstimo inconsistente.");
            if (s.CompletedProjects == null || s.Operations == null || s.Operations.ThisMonth == null
                || s.Operations.LastMonth == null || s.Operations.Total == null)
                throw new SaveFormatException("Projetos de operação ausentes no save.");
            if (s.OfferedPlans == null || s.OfferedPlans.Count == 0 || s.FairRegistrations == null || s.FairRegistrations.Contains(null)
                || s.ChannelStats == null || s.ChannelStats.Contains(null) || s.AdBudgetLevel < 0 || s.MarketingAccruedCents < 0)
                throw new SaveFormatException("Dados comerciais ausentes ou inválidos no save.");
            if (s.Employees.Count == 0 || !s.Employees.Exists(e => e != null && e.IsFounder))
                throw new SaveFormatException("Save sem fundador.");
            if (s.Benefits == null || s.BenefitsAccruedCents < 0) throw new SaveFormatException("Benefícios ausentes ou inválidos no save.");
            var inv = s.Investor;
            if (inv == null || inv.RoundsTaken == null || s.CompletedGoals == null || double.IsNaN(inv.Equity) || inv.Equity < 0 || inv.Equity >= 1
                || inv.InvestedCents < 0 || inv.DistributedCents < 0 || inv.Pressure < 0 || inv.GoalRevenueCents < 0
                || (inv.Equity > 0 && inv.GoalEndsAtMinutes <= 0))
                throw new SaveFormatException("Investidor ou metas inválidos no save.");
            foreach (var e in s.Employees)
                if (e == null || double.IsNaN(e.Morale) || e.Morale < 0 || e.Morale > 100 || !Enum.IsDefined(typeof(EmployeeRole), e.Role))
                    throw new SaveFormatException("Funcionário com moral ou papel inválido.");
            foreach (var c in s.Clients)
            {
                if (c == null || double.IsNaN(c.Satisfaction) || c.Satisfaction < 0 || c.Satisfaction > 100)
                    throw new SaveFormatException("Satisfação de cliente fora de 0–100.");
                if (c.AddOns == null) throw new SaveFormatException("Cliente sem lista de módulos.");
                if (string.IsNullOrEmpty(c.SegmentId) || string.IsNullOrEmpty(c.PlanId) || string.IsNullOrEmpty(c.ChannelId))
                    throw new SaveFormatException("Cliente sem segmento, plano ou canal.");
            }
            foreach (var n in s.TechnicalNotes)
            {
                if (n == null || n.EffectiveAtMinutes < n.PublishedAtMinutes)
                    throw new SaveFormatException("Nota Técnica com vigência anterior à publicação.");
            }
        }
    }
}
