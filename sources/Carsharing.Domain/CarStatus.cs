// <copyright file="CarStatus.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    /// <summary>Состояние автомобиля в автопарке.</summary>
    public enum CarStatus
    {
        /// <summary>Доступен для бронирования.</summary>
        Available,

        /// <summary>Закреплён действующей бронью.</summary>
        Reserved,

        /// <summary>Используется в поездке.</summary>
        InUse,

        /// <summary>Находится на обслуживании.</summary>
        Maintenance,
    }
}
