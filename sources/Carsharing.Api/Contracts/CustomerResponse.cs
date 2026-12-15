// <copyright file="CustomerResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System;

    /// <summary>Результат регистрации клиента.</summary>
    /// <param name="Id">Код клиента.</param>
    /// <param name="Name">Имя.</param>
    /// <param name="ApiKey">Ключ клиента, выдаваемый один раз.</param>
    public sealed record CustomerResponse(
        Guid Id,
        string Name,
        string ApiKey);
}
