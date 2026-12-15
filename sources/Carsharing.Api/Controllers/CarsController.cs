// <copyright file="CarsController.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Carsharing.Api.Contracts;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;

    /// <summary>Автопарк и обслуживание.</summary>
    [ApiController]
    [Route("api/cars")]
    public sealed class CarsController : ControllerBase
    {
        private readonly CarsharingDb db;
        private readonly TimeProvider clock;

        /// <summary>Инициализирует новый экземпляр класса <see cref="CarsController"/>.</summary>
        /// <param name="db">Контекст данных.</param>
        /// <param name="clock">Часы сервера.</param>
        public CarsController(CarsharingDb db, TimeProvider clock)
        {
            this.db = db;
            this.clock = clock;
        }

        /// <summary>Список машин с учётом срока брони.</summary>
        /// <param name="available">Только свободные машины.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet]
        [ProducesResponseType<CarResponse[]>(200)]
        public async Task<ActionResult<CarResponse[]>> ListAsync(bool available, CancellationToken token)
        {
            return await this.Cars(available: available).ToArrayAsync(token);
        }

        /// <summary>Состояние машины.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet("{id:guid}")]
        [ProducesResponseType<CarResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        public async Task<ActionResult<CarResponse>> GetAsync(Guid id, CancellationToken token)
        {
            return await this.Cars(id).SingleOrDefaultAsync(token)
                ?? throw new KeyNotFoundException("Машина не найдена.");
        }

        /// <summary>Зарегистрировать машину.</summary>
        /// <param name="request">Данные запроса.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ProducesResponseType<CarResponse>(201)]
        [ProducesResponseType<ProblemDetails>(400)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<CarResponse>> CreateAsync(CarRequest request, CancellationToken token)
        {
            var car = new Car(Guid.NewGuid(), request.Plate);
            await this.CheckPlateAsync(car, token);
            this.db.Set<Car>().Add(car);
            return this.Created($"/api/cars/{car.Id}", ResponseFor(car));
        }

        /// <summary>Сменить номер свободной машины.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="request">Данные запроса.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPut("{id:guid}")]
        [ProducesResponseType<CarResponse>(200)]
        [ProducesResponseType<ProblemDetails>(400)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<CarResponse>> UpdateAsync(Guid id, CarRequest request, CancellationToken token)
        {
            var car = await this.db.FindCarAsync(id, this.clock.GetUtcNow(), token);
            car.ChangePlate(request.Plate);
            await this.CheckPlateAsync(car, token);
            return ResponseFor(car);
        }

        /// <summary>Удалить свободную машину без истории.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id:guid}")]
        [ProducesResponseType(204)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken token)
        {
            var car = await this.db.FindCarAsync(id, this.clock.GetUtcNow(), token);
            if (car.Status != CarStatus.Available || await this.db.Set<Booking>().AnyAsync(b => b.Car.Id == id, token))
            {
                return this.Problem(statusCode: 409, detail: "Машина занята или имеет историю.");
            }

            this.db.Remove(car);
            return this.NoContent();
        }

        /// <summary>Отправить машину на обслуживание.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPost("{id:guid}/maintenance")]
        [ProducesResponseType<CarResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<CarResponse>> MaintainAsync(Guid id, CancellationToken token)
        {
            var now = this.clock.GetUtcNow();
            var car = await this.db.FindCarAsync(id, now, token);
            car.SendToMaintenance(now);
            return ResponseFor(car);
        }

        /// <summary>Вернуть машину после обслуживания.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id:guid}/maintenance")]
        [ProducesResponseType<CarResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        [ProducesResponseType<ProblemDetails>(409)]
        public async Task<ActionResult<CarResponse>> ReturnAsync(Guid id, CancellationToken token)
        {
            var car = await this.db.FindCarAsync(id, this.clock.GetUtcNow(), token);
            car.ReturnFromMaintenance();
            return ResponseFor(car);
        }

        private static CarResponse ResponseFor(Car car) => new CarResponse(car.Id, car.Plate, car.Status.ToString());

        private IQueryable<CarResponse> Cars(Guid? id = null, bool available = false)
        {
            var now = this.clock.GetUtcNow();
            var expired = this.db.Set<Booking>().Where(b => b.Status == BookingStatus.Active && b.ExpiresAt <= now);
            return this.db.Set<Car>().Where(c => id == null || c.Id == id).OrderBy(c => c.Plate)
                .Select(c => new
                {
                    c.Id,
                    c.Plate,
                    Status = c.Status == CarStatus.Reserved && expired.Any(b => b.Car.Id == c.Id) ? CarStatus.Available : c.Status,
                })
                .Where(c => !available || c.Status == CarStatus.Available)
                .Select(c => new CarResponse(c.Id, c.Plate, c.Status.ToString()));
        }

        private async Task CheckPlateAsync(Car car, CancellationToken token)
        {
            if (await this.db.Set<Car>().AnyAsync(c => c.Id != car.Id && c.Plate == car.Plate, token))
            {
                throw new DomainConflictException("Номер уже зарегистрирован.");
            }
        }
    }
}
