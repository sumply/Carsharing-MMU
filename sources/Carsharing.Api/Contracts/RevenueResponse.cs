// <copyright file="RevenueResponse.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Contracts
{
    /// <summary>Итоги за период.</summary>
    /// <param name="TripCount">Количество завершённых поездок.</param>
    /// <param name="Revenue">Начислено в рублях.</param>
    public sealed record RevenueResponse(
        int TripCount,
        decimal Revenue);
}
