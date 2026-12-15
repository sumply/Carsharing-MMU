// <copyright file="Entity.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;

    /// <summary>Сущность, идентичность которой задают её тип и постоянный идентификатор.</summary>
    public abstract class Entity
    {
        /// <summary>Инициализирует новый экземпляр класса <see cref="Entity"/>.</summary>
        /// <param name="id">Постоянный идентификатор.</param>
        /// <exception cref="ArgumentException">Идентификатор пуст.</exception>
        protected Entity(Guid id)
        {
            if (id == Guid.Empty)
            {
                throw new ArgumentException("Идентификатор не может быть пустым.", nameof(id));
            }

            this.Id = id;
        }

        /// <summary>Получает неизменяемый идентификатор.</summary>
        public Guid Id { get; }

        /// <inheritdoc/>
        public sealed override bool Equals(object? obj) =>
            obj is Entity other && this.GetType() == other.GetType() && this.Id == other.Id;

        /// <inheritdoc/>
        public sealed override int GetHashCode() => HashCode.Combine(this.GetType(), this.Id);
    }
}
