// <copyright file="CustomerRequest.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    using System.ComponentModel.DataAnnotations;

    /// <summary>Регистрация допущенного клиента.</summary>
    /// <param name="Name">Имя.</param>
    public sealed record CustomerRequest(
        [Required, StringLength(120)] string Name);
}
