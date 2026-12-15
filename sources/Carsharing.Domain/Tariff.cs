// <copyright file="Tariff.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;
    using System.Threading;

    /// <summary>Тариф с текущей ставкой в рублях за минуту.</summary>
    public sealed class Tariff : Entity
    {
        private readonly Lock rateLock = new Lock();
        private decimal rate;

        /// <summary>Инициализирует новый экземпляр класса <see cref="Tariff"/>.</summary>
        /// <param name="id">Постоянный идентификатор тарифа.</param>
        /// <param name="name">Название тарифа.</param>
        /// <param name="ratePerMinute">Положительная ставка в рублях с точностью до копейки.</param>
        /// <exception cref="ArgumentNullException">Название не передано.</exception>
        /// <exception cref="ArgumentException">Идентификатор пуст или название не содержит значимых символов.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Ставка равна нулю, меньше нуля или содержит долю копейки.</exception>
        public Tariff(Guid id, string name, decimal ratePerMinute)
            : base(id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            this.Name = name.Trim();
            this.ChangeRate(ratePerMinute);
        }

        /// <summary>Получает название тарифа.</summary>
        public string Name { get; private set; }

        /// <summary>Получает текущую ставку в рублях за минуту.</summary>
        public decimal RatePerMinute
        {
            get
            {
                lock (this.rateLock)
                {
                    return this.rate;
                }
            }
        }

        /// <summary>Устанавливает ставку для новых поездок.</summary>
        /// <param name="ratePerMinute">Положительная ставка в рублях с точностью до копейки.</param>
        /// <exception cref="ArgumentOutOfRangeException">Ставка равна нулю, меньше нуля или содержит долю копейки.</exception>
        public void ChangeRate(decimal ratePerMinute)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ratePerMinute);
            if (decimal.Round(ratePerMinute, 2) != ratePerMinute)
            {
                throw new ArgumentOutOfRangeException(nameof(ratePerMinute), ratePerMinute, "Ставка должна быть кратна одной копейке.");
            }

            lock (this.rateLock)
            {
                this.rate = ratePerMinute;
            }
        }

        /// <summary>Изменяет название и ставку для новых поездок.</summary>
        /// <param name="name">Новое название.</param>
        /// <param name="ratePerMinute">Новая ставка.</param>
        internal void Update(string name, decimal ratePerMinute)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            this.ChangeRate(ratePerMinute);
            this.Name = name.Trim();
        }
    }
}
