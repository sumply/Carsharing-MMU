// <copyright file="BookingRequest.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Заявка на бронь.</summary>
    /// <param name="CarId">Код машины.</param>
    public sealed record BookingRequest(
        [property: System.Text.Json.Serialization.JsonRequired] Guid CarId);
}
