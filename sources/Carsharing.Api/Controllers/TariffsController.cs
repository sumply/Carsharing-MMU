// <copyright file="TariffsController.cs" company="Автор">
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

    /// <summary>Тарифы аренды.</summary>
    [ApiController]
    [Route("api/tariffs")]
    public sealed class TariffsController : ControllerBase
    {
        private readonly CarsharingDb db;

        /// <summary>Инициализирует новый экземпляр класса <see cref="TariffsController"/>.</summary>
        /// <param name="db">Контекст данных.</param>
        public TariffsController(CarsharingDb db)
        {
            this.db = db;
        }

        /// <summary>Список тарифов.</summary>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet]
        [ProducesResponseType<TariffResponse[]>(200)]
        public async Task<ActionResult<TariffResponse[]>> ListAsync(CancellationToken token)
        {
            return await this.db.Set<Tariff>().OrderBy(t => t.Name)
                .Select(t => new TariffResponse(t.Id, t.Name, t.RatePerMinute)).ToArrayAsync(token);
        }

        /// <summary>Получить тариф.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [HttpGet("{id:guid}")]
        [ProducesResponseType<TariffResponse>(200)]
        [ProducesResponseType<ProblemDetails>(404)]
        public async Task<ActionResult<TariffResponse>> GetAsync(Guid id, CancellationToken token)
        {
            return ResponseFor(await this.FindAsync(id, token));
        }

        /// <summary>Добавить тариф.</summary>
        /// <param name="request">Данные запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ProducesResponseType<TariffResponse>(201)]
        [ProducesResponseType<ProblemDetails>(400)]
        public ActionResult<TariffResponse> Create(TariffRequest request)
        {
            var tariff = new Tariff(Guid.NewGuid(), request.Name, request.RatePerMinute);
            this.db.Add(tariff);
            return this.Created($"/api/tariffs/{tariff.Id}", ResponseFor(tariff));
        }

        /// <summary>Обновить тариф для будущих поездок.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="request">Данные запроса.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPut("{id:guid}")]
        [ProducesResponseType<TariffResponse>(200)]
        [ProducesResponseType<ProblemDetails>(400)]
        [ProducesResponseType<ProblemDetails>(404)]
        public async Task<ActionResult<TariffResponse>> UpdateAsync(Guid id, TariffRequest request, CancellationToken token)
        {
            var tariff = await this.FindAsync(id, token);
            tariff.Update(request.Name, request.RatePerMinute);
            return ResponseFor(tariff);
        }

        /// <summary>Удалить неиспользованный тариф.</summary>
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
            var tariff = await this.FindAsync(id, token);
            if (await this.db.Set<Trip>().AnyAsync(t => t.Tariff.Id == id, token))
            {
                return this.Problem(statusCode: 409, detail: "Тариф используется в истории поездок.");
            }

            this.db.Remove(tariff);
            return this.NoContent();
        }

        private static TariffResponse ResponseFor(Tariff tariff) => new TariffResponse(tariff.Id, tariff.Name, tariff.RatePerMinute);

        private async Task<Tariff> FindAsync(Guid id, CancellationToken token) =>
            await this.db.Set<Tariff>().SingleOrDefaultAsync(t => t.Id == id, token)
                ?? throw new KeyNotFoundException("Тариф не найден.");
    }
}
