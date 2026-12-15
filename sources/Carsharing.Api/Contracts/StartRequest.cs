// <copyright file="StartRequest.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Начало аренды.</summary>
    /// <param name="TariffId">Выбранный тариф.</param>
    public sealed record StartRequest(
        [property: System.Text.Json.Serialization.JsonRequired] Guid TariffId);
}
