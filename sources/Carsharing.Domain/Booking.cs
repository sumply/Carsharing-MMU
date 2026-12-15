// <copyright file="Booking.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;

    /// <summary>Бронь одного автомобиля одним клиентом на пятнадцать минут.</summary>
    public sealed class Booking : Entity
    {
        private const int DurationMinutes = 15;
        private volatile BookingStatus status = BookingStatus.Active;

        /// <summary>Инициализирует новый экземпляр класса <see cref="Booking"/>.</summary>
        /// <param name="customer">Владелец брони.</param>
        /// <param name="car">Закреплённый автомобиль.</param>
        /// <param name="now">Момент создания.</param>
        /// <exception cref="ArgumentOutOfRangeException">Срок истечения выходит за диапазон дат.</exception>
        private Booking(Customer customer, Car car, DateTimeOffset now)
            : base(Guid.NewGuid())
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(now, DateTimeOffset.MaxValue.AddMinutes(-DurationMinutes));
            this.Customer = customer;
            this.Car = car;
            this.CreatedAt = now.ToUniversalTime();
            this.ExpiresAt = this.CreatedAt.AddMinutes(DurationMinutes);
        }

        // EF Core связывает конструктор с сохранёнными значениями.
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Code Quality", "S1144", Justification = "EF Core")]
        private Booking(Guid id, DateTimeOffset createdAt, DateTimeOffset expiresAt)
            : base(id)
        {
            this.CreatedAt = createdAt;
            this.ExpiresAt = expiresAt;
        }

        /// <summary>Получает клиента, которому принадлежит бронь.</summary>
        public Customer Customer { get; private set; } = null!;

        /// <summary>Получает забронированный автомобиль.</summary>
        public Car Car { get; private set; } = null!;

        /// <summary>Получает момент создания брони в UTC.</summary>
        public DateTimeOffset CreatedAt { get; }

        /// <summary>Получает момент истечения брони в UTC.</summary>
        public DateTimeOffset ExpiresAt { get; }

        /// <summary>Получает состояние записи в истории бронирования.</summary>
        public BookingStatus Status
        {
            get => this.status;
            internal set => this.status = value;
        }

        /// <summary>Проверяет действие брони от момента создания до истечения, исключая правую границу.</summary>
        /// <param name="now">Момент проверки.</param>
        /// <returns>Действует ли бронь в указанный момент.</returns>
        public bool IsActiveAt(DateTimeOffset now) =>
            this.Status == BookingStatus.Active && this.CreatedAt <= now && now < this.ExpiresAt;

        /// <summary>Создаёт бронь, если клиент и машина свободны.</summary>
        /// <param name="customer">Клиент.</param>
        /// <param name="car">Выбранная машина.</param>
        /// <param name="now">Момент команды.</param>
        /// <param name="previous">Последняя незакрытая бронь клиента.</param>
        /// <param name="inTrip">Есть ли у клиента незавершённая поездка.</param>
        /// <returns>Новая бронь.</returns>
        internal static Booking Create(Customer customer, Car car, DateTimeOffset now, Booking? previous, bool inTrip)
        {
            if (inTrip || (previous != null && now < previous.ExpiresAt))
            {
                throw new DomainConflictException("У клиента уже есть действующая бронь или поездка.");
            }

            var booking = new Booking(customer, car, now);
            car.Reserve(booking);
            previous?.ExpireIfDue(now);
            return booking;
        }

        /// <summary>Освобождает машину по истечении срока действующей брони.</summary>
        /// <param name="now">Момент проверки.</param>
        internal void ExpireIfDue(DateTimeOffset now)
        {
            if (this.Status == BookingStatus.Active && this.ExpiresAt <= now)
            {
                this.Car.EndReservation(this, BookingStatus.Expired);
            }
        }

        /// <summary>Отменяет ещё действующую бронь.</summary>
        /// <param name="now">Момент отмены.</param>
        internal void Cancel(DateTimeOffset now)
        {
            this.EnsureActive(now);
            this.Car.EndReservation(this, BookingStatus.Cancelled);
        }

        /// <summary>Начинает поездку по действующей брони.</summary>
        /// <param name="tariff">Тариф при старте.</param>
        /// <param name="now">Момент старта.</param>
        /// <returns>Поездка с зафиксированной ставкой.</returns>
        internal Trip StartTrip(Tariff tariff, DateTimeOffset now)
        {
            this.EnsureActive(now);
            var trip = new Trip(this, tariff, now);
            this.Car.EndReservation(this, BookingStatus.Converted);
            return trip;
        }

        private void EnsureActive(DateTimeOffset now)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(now, this.CreatedAt);
            this.ExpireIfDue(now);
            if (this.Status != BookingStatus.Active)
            {
                throw new DomainConflictException("Бронь уже завершена.");
            }
        }
    }
}
