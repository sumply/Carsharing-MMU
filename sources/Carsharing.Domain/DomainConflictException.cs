// <copyright file="DomainConflictException.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;

    /// <summary>Команда противоречит текущему состоянию автопарка.</summary>
    public sealed class DomainConflictException : InvalidOperationException
    {
        /// <summary>Инициализирует новый экземпляр класса <see cref="DomainConflictException"/>.</summary>
        /// <param name="message">Причина отказа в выполнении команды.</param>
        public DomainConflictException(string message)
            : base(message)
        {
        }
    }
}
