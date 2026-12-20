using System;

namespace Game.Core.Kernel
{
    /// <summary>
    /// Gerador xorshift64* com estado serializável. A mesma semente produz a mesma
    /// sequência em qualquer plataforma, o que torna bugs e balanceamento reproduzíveis.
    /// Não usar System.Random (algoritmo não garantido entre runtimes) nem UnityEngine.Random.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed)
        {
            // Estado zero trava o xorshift; mistura a semente com splitmix64.
            _state = SplitMix64(seed == 0 ? 0x9E3779B97F4A7C15UL : seed);
            if (_state == 0) _state = 0x9E3779B97F4A7C15UL;
        }

        /// <summary>Estado interno, para salvar e restaurar a sequência exata.</summary>
        public ulong State
        {
            get => _state;
            set
            {
                if (value == 0) throw new ArgumentException("Estado zero é inválido para xorshift.", nameof(value));
                _state = value;
            }
        }

        public ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Double uniforme em [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>Inteiro uniforme em [minInclusive, maxExclusive).</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            ulong range = (ulong)((long)maxExclusive - minInclusive);
            return (int)(minInclusive + (long)(NextULong() % range));
        }

        public bool Chance(double probability) => NextDouble() < probability;

        private static ulong SplitMix64(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
