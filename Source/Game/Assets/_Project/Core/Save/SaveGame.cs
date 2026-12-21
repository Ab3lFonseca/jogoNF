using System;
using Game.Core.State;

namespace Game.Core.Save
{
    /// <summary>
    /// Envelope do arquivo de save. <see cref="SchemaVersion"/> muda sempre que o formato
    /// de <see cref="GameState"/> muda de forma incompatível, e cada mudança exige uma migração
    /// registrada no serializador (camada Infrastructure).
    /// </summary>
    [Serializable]
    public sealed class SaveGame
    {
        /// <summary>
        /// Histórico: v1 = spike da Fase 0. v2 = satisfação de clientes, prioridade e origem das tarefas,
        /// Notas Técnicas, agenda do fisco e contador de churn. v3 = escritório, candidatos, data de contratação,
        /// cliente de origem e data de conclusão das tarefas (chamados de suporte e poda).
        /// v4 = infraestrutura, campanha de marketing, último treinamento e módulos contratados por cliente.
        /// v5 = foco do fundador, limite de vendas e lista de espera, estágio, freelancer e empréstimo.
        /// v6 = projetos internos de operação concluídos e relatório de retorno.
        /// v7 = segmento, plano e canal por cliente, planos oferecidos, canais com custo e retorno, feiras e fila de
        /// espera detalhada (sai a campanha de marketing única da v4).
        /// v8 = papel, moral e última troca de papel dos funcionários, papel dos candidatos e benefícios.
        /// v9 = investidor com metas trimestrais, perda do comando e metas por fase cumpridas.
        /// </summary>
        public const int CurrentSchemaVersion = 9;

        public int SchemaVersion = CurrentSchemaVersion;
        /// <summary>Versão do jogo que gravou o arquivo (diagnóstico; não usada para compatibilidade).</summary>
        public string GameVersion = string.Empty;
        /// <summary>Momento real da gravação, em UTC, formato ISO 8601.</summary>
        public string SavedAtUtc = string.Empty;
        public GameState State;
    }

    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message) : base(message) { }
        public SaveFormatException(string message, Exception inner) : base(message, inner) { }
    }
}
