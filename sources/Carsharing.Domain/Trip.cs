// <copyright file="Trip.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;

    /// <summary>Поездка по брони со ставкой на момент начала.</summary>
    public sealed class Trip : Entity
    {
        private volatile Completion? completion;

        /// <summary>Инициализирует новый экземпляр класса <see cref="Trip"/>.</summary>
        /// <param name="booking">Исходная бронь.</param>
        /// <param name="tariff">Тариф, действующий при старте.</param>
        /// <param name="now">Момент начала поездки.</param>
        internal Trip(Booking booking, Tariff tariff, DateTimeOffset now)
            : base(Guid.NewGuid())
        {
            this.Booking = booking;
            this.Tariff = tariff;
            this.StartedAt = now.ToUniversalTime();
            this.RateAtStart = tariff.RatePerMinute;
        }

        // EF Core связывает конструктор с сохранёнными значениями.
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Code Quality", "S1144", Justification = "EF Core")]
        private Trip(Guid id, DateTimeOffset startedAt, decimal rateAtStart, DateTimeOffset? endedAt, decimal? amount)
            : base(id)
        {
            this.StartedAt = startedAt;
            this.RateAtStart = rateAtStart;
            if (endedAt.HasValue)
            {
                this.completion = new Completion(endedAt.Value, amount!.Value);
            }
        }

        /// <summary>Получает исходную бронь.</summary>
        public Booking Booking { get; private set; } = null!;

        /// <summary>Получает применённый тариф.</summary>
        public Tariff Tariff { get; private set; } = null!;

        /// <summary>Получает момент начала поездки в UTC.</summary>
        public DateTimeOffset StartedAt { get; }

        /// <summary>Получает ставку в рублях за минуту на момент старта.</summary>
        public decimal RateAtStart { get; }

        /// <summary>Получает момент завершения поездки в UTC, если она завершена.</summary>
        public DateTimeOffset? EndedAt => this.completion?.EndedAt;

        /// <summary>Получает начисление в рублях, если поездка завершена.</summary>
        public decimal? Amount => this.completion?.Amount;

        /// <summary>Фиксирует время завершения и начисление.</summary>
        /// <param name="now">Момент завершения поездки.</param>
        /// <exception cref="ArgumentOutOfRangeException">Момент завершения не позже старта.</exception>
        /// <exception cref="OverflowException">Начисление превышает диапазон суммы.</exception>
        internal void Complete(DateTimeOffset now)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(now, this.StartedAt);
            var elapsed = now - this.StartedAt;
            var billedMinutes = ((elapsed.Ticks - 1) / TimeSpan.TicksPerMinute) + 1;
            var amount = billedMinutes * this.RateAtStart;
            this.completion = new Completion(now.ToUniversalTime(), amount);
        }

        private sealed record Completion(DateTimeOffset EndedAt, decimal Amount);
    }
}
