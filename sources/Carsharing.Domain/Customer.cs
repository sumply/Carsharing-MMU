// <copyright file="Customer.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;

    /// <summary>Клиент, допущенный к аренде.</summary>
    public sealed class Customer : Entity
    {
        /// <summary>Инициализирует новый экземпляр класса <see cref="Customer"/>.</summary>
        /// <param name="id">Постоянный идентификатор клиента.</param>
        /// <param name="name">Отображаемое имя клиента.</param>
        /// <exception cref="ArgumentNullException">Имя не передано.</exception>
        /// <exception cref="ArgumentException">Идентификатор пуст или имя не содержит значимых символов.</exception>
        public Customer(Guid id, string name)
            : base(id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            this.Name = name.Trim();
        }

        /// <summary>Получает отображаемое имя клиента.</summary>
        public string Name { get; }
    }
}
