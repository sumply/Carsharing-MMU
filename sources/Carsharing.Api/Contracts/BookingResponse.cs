// <copyright file="BookingResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Бронь клиента.</summary>
    /// <param name="Id">Код брони.</param>
    /// <param name="CarId">Код машины.</param>
    /// <param name="CreatedAt">Создана в UTC.</param>
    /// <param name="ExpiresAt">Истекает в UTC.</param>
    /// <param name="Status">Active, Cancelled, Converted или Expired.</param>
    public sealed record BookingResponse(
        Guid Id,
        Guid CarId,
        DateTimeOffset CreatedAt,
        DateTimeOffset ExpiresAt,
        string Status);
}
