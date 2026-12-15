// <copyright file="RevenueController.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Controllers
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Carsharing.Api.Contracts;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.ModelBinding;
    using Microsoft.EntityFrameworkCore;

    /// <summary>Начисления за период.</summary>
    [ApiController]
    [Route("api/revenue")]
    public sealed class RevenueController : ControllerBase
    {
        private readonly CarsharingDb db;

        /// <summary>Инициализирует новый экземпляр класса <see cref="RevenueController"/>.</summary>
        /// <param name="db">Контекст данных.</param>
        public RevenueController(CarsharingDb db)
        {
            this.db = db;
        }

        /// <summary>Выручка за полуинтервал по моменту завершения.</summary>
        /// <param name="from">Начало периода включительно.</param>
        /// <param name="to">Конец периода исключительно.</param>
        /// <param name="token">Отмена запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        [ProducesResponseType<RevenueResponse>(200)]
        [ProducesResponseType<ProblemDetails>(400)]
        public async Task<ActionResult<RevenueResponse>> RevenueAsync([BindRequired] DateTimeOffset from, [BindRequired] DateTimeOffset to, CancellationToken token)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(to, from);
            var amounts = await this.db.Set<Trip>().Where(t => t.EndedAt >= from && t.EndedAt < to)
                .Select(t => t.Amount!.Value).ToArrayAsync(token);
            return new RevenueResponse(amounts.Length, amounts.Sum());
        }
    }
}
