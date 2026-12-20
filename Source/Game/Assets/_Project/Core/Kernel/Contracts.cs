using System;

namespace Game.Core.Kernel
{
    /// <summary>Log do núcleo, sem depender de engine. A Unity injeta uma implementação com Debug.Log.</summary>
    public interface ISimulationLogger
    {
        void Info(string message);
        void Warning(string message);
        void Error(string message);
    }

    public sealed class NullSimulationLogger : ISimulationLogger
    {
        public static readonly NullSimulationLogger Instance = new NullSimulationLogger();
        private NullSimulationLogger() { }
        public void Info(string message) { }
        public void Warning(string message) { }
        public void Error(string message) { }
    }

    /// <summary>Contexto entregue a cada sistema em cada tick de 1 minuto de jogo.</summary>
    public readonly struct TickContext
    {
        public readonly GameTime Now;
        public TickContext(GameTime now) => Now = now;
    }

    /// <summary>Sistema de simulação. Executado em ordem fixa, uma vez por minuto de jogo.</summary>
    public interface ISimulationSystem
    {
        void Tick(in TickContext context);
    }

    /// <summary>Resultado de um comando do jogador. Falhas de regra não usam exceção.</summary>
    public readonly struct CommandResult
    {
        public readonly bool Success;
        public readonly string ErrorCode;
        public readonly string Detail;

        private CommandResult(bool success, string errorCode, string detail)
        {
            Success = success;
            ErrorCode = errorCode;
            Detail = detail;
        }

        public static CommandResult Ok() => new CommandResult(true, null, null);

        /// <param name="errorCode">Chave estável (ex.: "task.not_found"), usada pela UI para localizar a mensagem.</param>
        public static CommandResult Fail(string errorCode, string detail = null)
        {
            if (string.IsNullOrWhiteSpace(errorCode)) throw new ArgumentException("Código de erro obrigatório.", nameof(errorCode));
            return new CommandResult(false, errorCode, detail);
        }

        public override string ToString() => Success ? "Ok" : $"Fail({ErrorCode}{(Detail != null ? ": " + Detail : "")})";
    }
}
