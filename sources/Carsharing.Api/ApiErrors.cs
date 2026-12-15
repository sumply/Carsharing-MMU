// <copyright file="ApiErrors.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Diagnostics;
    using Microsoft.AspNetCore.Http;
    using Microsoft.EntityFrameworkCore;
    using Npgsql;

    /// <summary>Преобразует ошибки команд в ответы Problem Details.</summary>
    internal sealed class ApiErrors : IExceptionHandler
    {
        /// <inheritdoc/>
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (status, detail) = exception switch
            {
                ArgumentException => (400, exception.Message),
                KeyNotFoundException => (404, exception.Message),
                DomainConflictException e => (409, e.Message),
                DbUpdateException { InnerException: PostgresException { SqlState: "23505" or "23503" } } => (409, "Конфликт записей в базе."),
                _ => (500, "Внутренняя ошибка сервера."),
            };
            await Results.Problem(statusCode: status, detail: detail).ExecuteAsync(httpContext).ConfigureAwait(false);
            return true;
        }
    }
}
