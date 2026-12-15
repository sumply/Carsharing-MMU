// <copyright file="RentalService.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>Ведёт историю бронирования и поездок и согласует изменения клиента и машины в одном автопарке.</summary>
    public sealed class RentalService
    {
        private readonly Fleet fleet;
        private readonly List<Booking> bookings = new List<Booking>();
        private readonly List<Trip> trips = new List<Trip>();

        /// <summary>Инициализирует новый экземпляр класса <see cref="RentalService"/>.</summary>
        /// <param name="fleet">Автопарк, для которого ведётся история.</param>
        internal RentalService(Fleet fleet)
        {
            this.fleet = fleet;
        }

        /// <summary>Получает снимок истории бронирования автопарка.</summary>
        public IReadOnlyList<Booking> Bookings
        {
            get
            {
                lock (this.fleet.SyncRoot)
                {
                    return this.bookings.ToArray();
                }
            }
        }

        /// <summary>Получает снимок списка поездок автопарка.</summary>
        public IReadOnlyList<Trip> Trips
        {
            get
            {
                lock (this.fleet.SyncRoot)
                {
                    return this.trips.ToArray();
                }
            }
        }

        /// <summary>Закрепляет автомобиль за свободным клиентом на пятнадцать минут.</summary>
        /// <param name="customer">Клиент, создающий бронь.</param>
        /// <param name="carId">Идентификатор автомобиля в этом парке.</param>
        /// <param name="now">Момент создания.</param>
        /// <returns>Запись, добавленная в историю бронирования.</returns>
        /// <exception cref="ArgumentNullException">Клиент не передан.</exception>
        /// <exception cref="KeyNotFoundException">В парке нет автомобиля с таким идентификатором.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Срок истечения выходит за диапазон дат.</exception>
        /// <exception cref="DomainConflictException">Автомобиль или клиент занят.</exception>
        public Booking Reserve(Customer customer, Guid carId, DateTimeOffset now)
        {
            ArgumentNullException.ThrowIfNull(customer);
            lock (this.fleet.SyncRoot)
            {
                var car = this.fleet.Cars.FirstOrDefault(item => item.Id == carId)
                    ?? throw new KeyNotFoundException("Автомобиль отсутствует в автопарке.");
                var previous = this.bookings.FirstOrDefault(b => b.Customer.Id == customer.Id && b.Status == BookingStatus.Active);
                var inTrip = this.trips.Any(t => t.Booking.Customer.Id == customer.Id && t.EndedAt == null);
                var booking = Booking.Create(customer, car, now, previous, inTrip);
                this.bookings.Add(booking);
                return booking;
            }
        }

        /// <summary>Возвращает снимок доступных машин с учётом срока текущих броней.</summary>
        /// <param name="now">Момент проверки доступности.</param>
        /// <returns>Доступные автомобили парка.</returns>
        public IReadOnlyList<Car> FindAvailableCars(DateTimeOffset now)
        {
            lock (this.fleet.SyncRoot)
            {
                return this.fleet.Cars.Where(car => car.IsAvailableAt(now)).ToArray();
            }
        }

        /// <summary>Отменяет действующую бронь по команде владельца.</summary>
        /// <param name="customer">Клиент, запросивший отмену.</param>
        /// <param name="bookingId">Идентификатор записи в истории.</param>
        /// <param name="now">Момент отмены.</param>
        /// <exception cref="ArgumentNullException">Клиент не передан.</exception>
        /// <exception cref="KeyNotFoundException">Бронь отсутствует.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Момент отмены предшествует созданию брони.</exception>
        /// <exception cref="DomainConflictException">Бронь принадлежит другому клиенту или уже завершена.</exception>
        public void Cancel(Customer customer, Guid bookingId, DateTimeOffset now)
        {
            ArgumentNullException.ThrowIfNull(customer);
            lock (this.fleet.SyncRoot)
            {
                this.GetOwnedBooking(customer, bookingId).Cancel(now);
            }
        }

        /// <summary>Обрабатывает истечение одной брони. Повторный вызов сохраняет результат.</summary>
        /// <param name="bookingId">Идентификатор записи в истории.</param>
        /// <param name="now">Момент проверки срока.</param>
        /// <exception cref="KeyNotFoundException">Бронь отсутствует.</exception>
        public void Expire(Guid bookingId, DateTimeOffset now)
        {
            lock (this.fleet.SyncRoot)
            {
                this.GetBooking(bookingId).ExpireIfDue(now);
            }
        }

        /// <summary>Начинает поездку по действующей брони владельца и запоминает текущую ставку.</summary>
        /// <param name="customer">Клиент, который начинает поездку.</param>
        /// <param name="bookingId">Идентификатор исходной брони.</param>
        /// <param name="tariff">Применяемый тариф.</param>
        /// <param name="now">Момент старта.</param>
        /// <returns>Созданная поездка.</returns>
        /// <exception cref="ArgumentNullException">Клиент или тариф не передан.</exception>
        /// <exception cref="KeyNotFoundException">Бронь отсутствует.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Момент старта предшествует созданию брони.</exception>
        /// <exception cref="DomainConflictException">Бронь принадлежит другому клиенту или уже завершена.</exception>
        public Trip StartTrip(Customer customer, Guid bookingId, Tariff tariff, DateTimeOffset now)
        {
            ArgumentNullException.ThrowIfNull(customer);
            ArgumentNullException.ThrowIfNull(tariff);
            lock (this.fleet.SyncRoot)
            {
                var trip = this.GetOwnedBooking(customer, bookingId).StartTrip(tariff, now);
                this.trips.Add(trip);
                return trip;
            }
        }

        /// <summary>Завершает поездку владельца, фиксирует начисление и освобождает машину.</summary>
        /// <param name="customer">Клиент, который завершает поездку.</param>
        /// <param name="tripId">Идентификатор поездки.</param>
        /// <param name="now">Момент завершения.</param>
        /// <exception cref="ArgumentNullException">Клиент не передан.</exception>
        /// <exception cref="KeyNotFoundException">Поездка отсутствует.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Момент завершения не позже старта.</exception>
        /// <exception cref="DomainConflictException">Поездка принадлежит другому клиенту или уже завершена.</exception>
        /// <exception cref="OverflowException">Начисление превышает диапазон суммы.</exception>
        public void FinishTrip(Customer customer, Guid tripId, DateTimeOffset now)
        {
            ArgumentNullException.ThrowIfNull(customer);
            lock (this.fleet.SyncRoot)
            {
                var trip = this.trips.FirstOrDefault(item => item.Id == tripId)
                    ?? throw new KeyNotFoundException("Поездка отсутствует в истории автопарка.");
                if (trip.Booking.Customer.Id != customer.Id)
                {
                    throw new DomainConflictException("Завершить поездку может только её владелец.");
                }

                trip.Booking.Car.FinishTrip(trip, now);
            }
        }

        /// <summary>Считает выручку по завершениям за период с исключённой правой границей.</summary>
        /// <param name="from">Начало периода включительно.</param>
        /// <param name="to">Конец периода исключительно.</param>
        /// <returns>Количество завершённых поездок и начисленная сумма в рублях.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Конец периода не позже начала.</exception>
        /// <exception cref="OverflowException">Итог превышает диапазон суммы.</exception>
        public (int TripCount, decimal Revenue) GetRevenue(DateTimeOffset from, DateTimeOffset to)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(to, from);
            lock (this.fleet.SyncRoot)
            {
                var amounts = this.trips.Where(t => t.EndedAt >= from && t.EndedAt < to)
                    .Select(t => t.Amount!.Value).ToArray();
                return (amounts.Length, amounts.Sum());
            }
        }

        private Booking GetOwnedBooking(Customer customer, Guid bookingId)
        {
            var booking = this.GetBooking(bookingId);
            if (booking.Customer.Id != customer.Id)
            {
                throw new DomainConflictException("Управлять бронью может только её владелец.");
            }

            return booking;
        }

        private Booking GetBooking(Guid bookingId) =>
            this.bookings.FirstOrDefault(item => item.Id == bookingId)
            ?? throw new KeyNotFoundException("Бронь отсутствует в истории автопарка.");
    }
}
