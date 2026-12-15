// <copyright file="CarResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Состояние машины с учётом срока брони.</summary>
    /// <param name="Id">Код машины.</param>
    /// <param name="Plate">Регистрационный номер.</param>
    /// <param name="Status">Available, Reserved, InUse или Maintenance.</param>
    public sealed record CarResponse(
        Guid Id,
        string Plate,
        string Status);
}
