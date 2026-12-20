using System;
using System.Globalization;

namespace Game.Core.Kernel
{
    /// <summary>
    /// Instante do jogo, em minutos desde o início da campanha.
    /// O calendário usa o gregoriano real a partir de <see cref="Epoch"/>, para que meses,
    /// fins de semana e datas de vigência de Notas Técnicas façam sentido para o jogador.
    /// </summary>
    [Serializable]
    public readonly struct GameTime : IEquatable<GameTime>, IComparable<GameTime>
    {
        public const int MinutesPerHour = 60;
        public const int MinutesPerDay = 24 * MinutesPerHour;

        /// <summary>Início de toda campanha: segunda-feira, 4 de janeiro de 2027, 00:00.</summary>
        public static readonly DateTime Epoch = new DateTime(2027, 1, 4, 0, 0, 0, DateTimeKind.Unspecified);

        public readonly long TotalMinutes;

        public GameTime(long totalMinutes)
        {
            if (totalMinutes < 0) throw new ArgumentOutOfRangeException(nameof(totalMinutes), "O tempo de jogo não pode ser negativo.");
            TotalMinutes = totalMinutes;
        }

        public DateTime ToDateTime() => Epoch.AddMinutes(TotalMinutes);

        public int MinuteOfDay => (int)(TotalMinutes % MinutesPerDay);
        public int Hour => MinuteOfDay / MinutesPerHour;
        public int Day => ToDateTime().Day;
        public int Month => ToDateTime().Month;
        public int Year => ToDateTime().Year;
        public DayOfWeek DayOfWeek => ToDateTime().DayOfWeek;
        public bool IsWeekend => DayOfWeek == DayOfWeek.Saturday || DayOfWeek == DayOfWeek.Sunday;
        public bool IsStartOfDay => MinuteOfDay == 0;
        public bool IsStartOfMonth => IsStartOfDay && Day == 1;

        public GameTime AddMinutes(long minutes) => new GameTime(checked(TotalMinutes + minutes));

        public bool Equals(GameTime other) => TotalMinutes == other.TotalMinutes;
        public override bool Equals(object obj) => obj is GameTime other && Equals(other);
        public override int GetHashCode() => TotalMinutes.GetHashCode();
        public int CompareTo(GameTime other) => TotalMinutes.CompareTo(other.TotalMinutes);
        public static bool operator ==(GameTime a, GameTime b) => a.Equals(b);
        public static bool operator !=(GameTime a, GameTime b) => !a.Equals(b);

        public override string ToString() => ToDateTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
