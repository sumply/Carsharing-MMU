// <copyright file="CarRequest.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System.ComponentModel.DataAnnotations;

    /// <summary>Регистрация или смена номера.</summary>
    /// <param name="Plate">Номер автомобиля.</param>
    public sealed record CarRequest(
        [Required, StringLength(32)] string Plate);
}
