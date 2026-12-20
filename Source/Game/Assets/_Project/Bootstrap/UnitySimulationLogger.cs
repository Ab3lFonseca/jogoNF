using Game.Core.Kernel;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>Encaminha o log do núcleo para o log da Unity (Player.log na build).</summary>
    public sealed class UnitySimulationLogger : ISimulationLogger
    {
        public void Info(string message) => Debug.Log(message);
        public void Warning(string message) => Debug.LogWarning(message);
        public void Error(string message) => Debug.LogError(message);
    }
}
