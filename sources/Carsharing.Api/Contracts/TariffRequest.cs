// <copyright file="TariffRequest.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System.ComponentModel.DataAnnotations;

    /// <summary>Параметры тарифа.</summary>
    /// <param name="Name">Название.</param>
    /// <param name="RatePerMinute">Рубли за начатую минуту.</param>
    public sealed record TariffRequest(
        [Required, StringLength(120)] string Name,
        [property: System.Text.Json.Serialization.JsonRequired]
        [Range(typeof(decimal), "0.01", "9999999999.99", ParseLimitsInInvariantCulture = true)] decimal RatePerMinute);
}
