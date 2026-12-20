using System;
using System.Globalization;

namespace Game.Core.Kernel
{
    /// <summary>
    /// Valor monetário em centavos de real. Nunca usar float/double para dinheiro:
    /// arredondamento acumulado quebra o balanceamento e a reprodutibilidade.
    /// </summary>
    [Serializable]
    public readonly struct Money : IEquatable<Money>, IComparable<Money>
    {
        public readonly long Cents;

        public Money(long cents) => Cents = cents;

        public static Money Zero => new Money(0);
        public static Money FromReais(long reais) => new Money(checked(reais * 100));

        public bool IsNegative => Cents < 0;

        public static Money operator +(Money a, Money b) => new Money(checked(a.Cents + b.Cents));
        public static Money operator -(Money a, Money b) => new Money(checked(a.Cents - b.Cents));
        public static Money operator -(Money a) => new Money(checked(-a.Cents));
        public static Money operator *(Money a, int factor) => new Money(checked(a.Cents * factor));
        public static bool operator <(Money a, Money b) => a.Cents < b.Cents;
        public static bool operator >(Money a, Money b) => a.Cents > b.Cents;
        public static bool operator <=(Money a, Money b) => a.Cents <= b.Cents;
        public static bool operator >=(Money a, Money b) => a.Cents >= b.Cents;
        public static bool operator ==(Money a, Money b) => a.Cents == b.Cents;
        public static bool operator !=(Money a, Money b) => a.Cents != b.Cents;

        public bool Equals(Money other) => Cents == other.Cents;
        public override bool Equals(object obj) => obj is Money other && Equals(other);
        public override int GetHashCode() => Cents.GetHashCode();
        public int CompareTo(Money other) => Cents.CompareTo(other.Cents);

        /// <summary>Formato invariante para logs (ex.: "-1234.56"). A UI formata com a cultura do jogador.</summary>
        public override string ToString()
        {
            long abs = Math.Abs(Cents);
            string sign = Cents < 0 ? "-" : string.Empty;
            return string.Format(CultureInfo.InvariantCulture, "{0}{1}.{2:00}", sign, abs / 100, abs % 100);
        }
    }
}
