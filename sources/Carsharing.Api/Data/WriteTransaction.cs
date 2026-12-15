// <copyright file="WriteTransaction.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Data
{
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc.Filters;
    using Microsoft.AspNetCore.Mvc.Infrastructure;
    using Microsoft.EntityFrameworkCore;

    /// <summary>Сериализует команды одного парка между экземплярами API до чтения занятости.</summary>
    internal sealed class WriteTransaction : IAsyncActionFilter
    {
        private readonly CarsharingDb db;

        /// <summary>Инициализирует новый экземпляр класса <see cref="WriteTransaction"/>.</summary>
        /// <param name="db">Контекст запроса.</param>
        public WriteTransaction(CarsharingDb db)
        {
            this.db = db;
        }

        /// <inheritdoc/>
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (HttpMethods.IsGet(context.HttpContext.Request.Method))
            {
                await next();
                return;
            }

            var token = context.HttpContext.RequestAborted;
            await using var transaction = await this.db.Database.BeginTransactionAsync(token);
            if (this.db.Database.IsNpgsql())
            {
                // Единый парк MVP. Блокировка освобождается при фиксации или откате транзакции.
                await this.db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(72105261)", token);
            }

            var result = await next();

            // Контроллер может вернуть Problem Details без исключения.
            if (result.Exception != null || result.Canceled || result.Result is IStatusCodeActionResult { StatusCode: >= 400 })
            {
                return;
            }

            await this.db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
    }
}
