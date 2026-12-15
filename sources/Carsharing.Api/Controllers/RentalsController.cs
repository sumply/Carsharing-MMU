// <copyright file="RentalsController.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Carsharing.Api.Contracts;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;

    /// <summary>Бронирование и поездки клиента.</summary>
    [ApiController]
    [Authorize(Roles = "Customer")]
    [Route("api")]
    public sealed class RentalsController : ControllerBase
    {
        private readonly CarsharingDb db;
        private readonly TimeProvider clock;

        /// <summary>Инициализирует новый экземпляр класса <see cref="RentalsController"/>.</summary>
        /// <param name="db">Контекст запроса.</param>
        /// <param name="clock">Часы сервера.</param>
        public RentalsController(CarsharingDb db, TimeProvider clock)
        {
            this.db = db;
            this.clock = clock;
        }

        private Guid CustomerId => Guid.Parse(this.User.Identity!.Name!);

        /// <summary>Забронировать машину на пятнадцать минут.</summary>
        /// <param name="request">Данные запроса.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpPost("bookings")]
        [ProducesResponseType<BookingResponse>(201)]
        [ProducesResponseType<ProblemDetails>(400)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<BookingResponse>> ReserveAsync(BookingRequest request, CancellationToken token)
        {
            var now = this.clock.GetUtcNow();
            var customerId = this.CustomerId;
            var customer = await this.db.Set<Customer>().SingleAsync(c => c.Id == customerId, token);
            var car = await this.db.FindCarAsync(request.CarId, now, token);
            var previous = await this.db.Set<Booking>().Include(b => b.Car)
                .SingleOrDefaultAsync(b => b.Customer.Id == customerId && b.Status == BookingStatus.Active, token);
            var inTrip = await this.db.Set<Trip>().AnyAsync(t => t.Booking.Customer.Id == customerId && t.EndedAt == null, token);
            var booking = Booking.Create(customer, car, now, previous, inTrip);

            // Закрываем истёкшие брони до вставки, чтобы освободить уникальные индексы.
            await this.db.SaveChangesAsync(token);
            this.db.Add(booking);
            return this.Created($"/api/bookings/{booking.Id}", this.ResponseFor(booking));
        }

        /// <summary>Получить свою бронь.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet("bookings/{id:guid}")]
        [ProducesResponseType<BookingResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        public async Task<ActionResult<BookingResponse>> BookingAsync(Guid id, CancellationToken token)
        {
            return this.ResponseFor(await this.OwnBookingAsync(id, token));
        }

        /// <summary>Отменить свою бронь.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpPost("bookings/{id:guid}/cancel")]
        [ProducesResponseType<BookingResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<BookingResponse>> CancelAsync(Guid id, CancellationToken token)
        {
            var booking = await this.OwnBookingAsync(id, token);
            booking.Cancel(this.clock.GetUtcNow());
            return this.ResponseFor(booking);
        }

        /// <summary>Начать поездку по своей брони.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="request">Данные запроса.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpPost("bookings/{id:guid}/trips")]
        [ProducesResponseType<TripResponse>(201)]
        [ProducesResponseType<ProblemDetails>(400)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<TripResponse>> StartAsync(Guid id, StartRequest request, CancellationToken token)
        {
            var booking = await this.OwnBookingAsync(id, token);
            var tariff = await this.db.Set<Tariff>().SingleOrDefaultAsync(t => t.Id == request.TariffId, token)
                ?? throw new KeyNotFoundException("Тариф не найден.");
            var trip = booking.StartTrip(tariff, this.clock.GetUtcNow());
            this.db.Add(trip);
            return this.Created($"/api/trips/{trip.Id}", ResponseFor(trip));
        }

        /// <summary>Получить свою поездку.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet("trips/{id:guid}")]
        [ProducesResponseType<TripResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        public async Task<ActionResult<TripResponse>> TripAsync(Guid id, CancellationToken token)
        {
            return ResponseFor(await this.OwnTripAsync(id, token));
        }

        /// <summary>Завершить поездку и начислить стоимость.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpPost("trips/{id:guid}/finish")]
        [ProducesResponseType<TripResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<TripResponse>> FinishAsync(Guid id, CancellationToken token)
        {
            var trip = await this.OwnTripAsync(id, token);
            trip.Booking.Car.FinishTrip(trip, this.clock.GetUtcNow());
            return ResponseFor(trip);
        }

        private static TripResponse ResponseFor(Trip trip) =>
            new TripResponse(trip.Id, trip.Booking.Id, trip.Tariff.Id, trip.RateAtStart, trip.StartedAt, trip.EndedAt, trip.Amount);

        private async Task<Booking> OwnBookingAsync(Guid id, CancellationToken token) =>
            await this.db.Set<Booking>().Include(b => b.Car)
                .SingleOrDefaultAsync(b => b.Id == id && b.Customer.Id == this.CustomerId, token)
                ?? throw new KeyNotFoundException("Бронь не найдена.");

        private async Task<Trip> OwnTripAsync(Guid id, CancellationToken token) =>
            await this.db.Set<Trip>().Include(t => t.Tariff).Include(t => t.Booking).ThenInclude(b => b.Car)
                .SingleOrDefaultAsync(t => t.Id == id && t.Booking.Customer.Id == this.CustomerId, token)
                ?? throw new KeyNotFoundException("Поездка не найдена.");

        private BookingResponse ResponseFor(Booking booking)
        {
            var expired = booking.Status == BookingStatus.Active && booking.ExpiresAt <= this.clock.GetUtcNow();
            var status = expired ? BookingStatus.Expired : booking.Status;
            return new BookingResponse(booking.Id, booking.Car.Id, booking.CreatedAt, booking.ExpiresAt, status.ToString());
        }
    }
}
