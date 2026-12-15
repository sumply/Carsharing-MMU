// <copyright file="Car.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;
    using System.Threading;

    /// <summary>Автомобиль с постоянным идентификатором, сменным номером и состоянием доступности.</summary>
    public sealed class Car : Entity
    {
        private readonly Lock stateLock = new Lock();
        private volatile CarStatus status;

        // В памяти бронь хранит сам автомобиль. В API срок проверяется при загрузке из БД.
        private Booking? reservation;

        /// <summary>Инициализирует новый экземпляр класса <see cref="Car"/> в доступном состоянии.</summary>
        /// <param name="id">Постоянный идентификатор автомобиля.</param>
        /// <param name="plate">Регистрационный номер. Внешние пробелы удаляются, буквы переводятся в верхний регистр.</param>
        /// <exception cref="ArgumentNullException">Номер не передан.</exception>
        /// <exception cref="ArgumentException">Идентификатор пуст или номер не содержит значимых символов.</exception>
        public Car(Guid id, string plate)
            : base(id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(plate);
            this.Plate = plate.Trim().ToUpperInvariant();
        }

        /// <summary>Получает нормализованный регистрационный номер.</summary>
        public string Plate { get; private set; }

        /// <summary>Получает текущее состояние автомобиля.</summary>
        public CarStatus Status => this.status;

        /// <summary>Переводит доступный автомобиль в обслуживание.</summary>
        /// <exception cref="DomainConflictException">Автомобиль недоступен.</exception>
        public void SendToMaintenance() => this.SendToMaintenance(DateTimeOffset.UtcNow);

        /// <summary>Учитывает истечение текущей брони и переводит машину в обслуживание.</summary>
        /// <param name="now">Момент команды.</param>
        /// <exception cref="DomainConflictException">Автомобиль занят или уже на обслуживании.</exception>
        public void SendToMaintenance(DateTimeOffset now)
        {
            lock (this.stateLock)
            {
                this.EnsureAvailable(now);
                this.status = CarStatus.Maintenance;
            }
        }

        /// <summary>Возвращает автомобиль из обслуживания в доступный парк.</summary>
        /// <exception cref="DomainConflictException">Автомобиль не находится на обслуживании.</exception>
        public void ReturnFromMaintenance()
        {
            lock (this.stateLock)
            {
                if (this.status != CarStatus.Maintenance)
                {
                    throw new DomainConflictException("Автомобиль не находится на обслуживании.");
                }

                this.status = CarStatus.Available;
            }
        }

        /// <summary>Меняет номер свободного автомобиля.</summary>
        /// <param name="plate">Новый регистрационный номер.</param>
        internal void ChangePlate(string plate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(plate);
            if (this.status != CarStatus.Available)
            {
                throw new DomainConflictException("Сменить номер можно только у свободной машины.");
            }

            this.Plate = plate.Trim().ToUpperInvariant();
        }

        /// <summary>Учитывает состояние машины и срок закреплённой брони.</summary>
        /// <param name="now">Момент проверки.</param>
        /// <returns>Можно ли забронировать автомобиль.</returns>
        internal bool IsAvailableAt(DateTimeOffset now)
        {
            lock (this.stateLock)
            {
                return this.CanReserveAt(now);
            }
        }

        /// <summary>Закрепляет новую бронь, сохраняя истекшую запись в истории.</summary>
        /// <param name="booking">Бронь на этот автомобиль.</param>
        /// <exception cref="DomainConflictException">Автомобиль занят.</exception>
        internal void Reserve(Booking booking)
        {
            lock (this.stateLock)
            {
                this.EnsureAvailable(booking.CreatedAt);
                this.reservation = booking;
                this.status = CarStatus.Reserved;
            }
        }

        /// <summary>Завершает текущую поездку и освобождает автомобиль.</summary>
        /// <param name="trip">Текущая поездка машины.</param>
        /// <param name="now">Момент завершения.</param>
        /// <exception cref="DomainConflictException">Поездка уже завершена или машина закреплена за другой бронью.</exception>
        internal void FinishTrip(Trip trip, DateTimeOffset now)
        {
            lock (this.stateLock)
            {
                if (trip.EndedAt.HasValue || this.status != CarStatus.InUse || trip.Booking.Car != this)
                {
                    throw new DomainConflictException("Поездка уже завершена или машина используется другой бронью.");
                }

                trip.Complete(now);
                this.status = CarStatus.Available;
            }
        }

        /// <summary>Завершает бронь и передаёт машину в поездку либо освобождает её.</summary>
        /// <param name="booking">Бронь на эту машину.</param>
        /// <param name="outcome">Отмена, истечение срока или начало поездки.</param>
        internal void EndReservation(Booking booking, BookingStatus outcome)
        {
            lock (this.stateLock)
            {
                if (outcome == BookingStatus.Expired && booking.Status != BookingStatus.Active)
                {
                    return;
                }

                if (this.status != CarStatus.Reserved || booking.Car != this || booking.Status != BookingStatus.Active)
                {
                    throw new DomainConflictException("Бронь уже завершена.");
                }

                booking.Status = outcome;
                this.reservation = null;
                this.status = outcome == BookingStatus.Converted ? CarStatus.InUse : CarStatus.Available;
            }
        }

        private bool CanReserveAt(DateTimeOffset now) =>
            this.status == CarStatus.Available || (this.status == CarStatus.Reserved && this.reservation?.ExpiresAt <= now);

        private void EnsureAvailable(DateTimeOffset now)
        {
            if (!this.CanReserveAt(now))
            {
                throw new DomainConflictException("Автомобиль недоступен.");
            }

            if (this.reservation != null)
            {
                this.reservation.Status = BookingStatus.Expired;
                this.reservation = null;
            }
        }
    }
}
