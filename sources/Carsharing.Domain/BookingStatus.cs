// <copyright file="BookingStatus.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    /// <summary>Состояние брони в истории аренды.</summary>
    public enum BookingStatus
    {
        /// <summary>Бронь ожидает действий владельца или обработки срока.</summary>
        Active,

        /// <summary>Бронь отменена владельцем.</summary>
        Cancelled,

        /// <summary>Срок брони истёк.</summary>
        Expired,

        /// <summary>По брони началась поездка.</summary>
        Converted,
    }
}
