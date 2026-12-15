// <copyright file="TripResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Сведения о поездке.</summary>
    /// <param name="Id">Код поездки.</param>
    /// <param name="BookingId">Исходная бронь.</param>
    /// <param name="TariffId">Тариф.</param>
    /// <param name="RateAtStart">Ставка на старте.</param>
    /// <param name="StartedAt">Начало в UTC.</param>
    /// <param name="EndedAt">Конец в UTC.</param>
    /// <param name="Amount">Начисление в рублях.</param>
    public sealed record TripResponse(
        Guid Id,
        Guid BookingId,
        Guid TariffId,
        decimal RateAtStart,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt,
        decimal? Amount);
}
