// <copyright file="TariffResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Действующий тариф.</summary>
    /// <param name="Id">Код тарифа.</param>
    /// <param name="Name">Название.</param>
    /// <param name="RatePerMinute">Стоимость минуты в рублях.</param>
    public sealed record TariffResponse(
        Guid Id,
        string Name,
        decimal RatePerMinute);
}
