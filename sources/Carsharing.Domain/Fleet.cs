// <copyright file="Fleet.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    /// <summary>Автопарк с уникальными идентификаторами и регистрационными номерами автомобилей.</summary>
    public sealed class Fleet
    {
        private readonly List<Car> cars = new List<Car>();

        /// <summary>Инициализирует новый экземпляр класса <see cref="Fleet"/> с пустым парком.</summary>
        public Fleet()
        {
            this.Rentals = new RentalService(this);
        }

        /// <summary>Получает доступный для чтения состав автопарка.</summary>
        public IReadOnlyList<Car> Cars
        {
            get
            {
                lock (this.SyncRoot)
                {
                    return this.cars.ToArray();
                }
            }
        }

        /// <summary>Получает службу аренды этого автопарка.</summary>
        public RentalService Rentals { get; }

        /// <summary>Получает объект синхронизации состава парка и команд аренды.</summary>
        internal Lock SyncRoot { get; } = new Lock();

        /// <summary>Регистрирует автомобиль в парке.</summary>
        /// <param name="car">Добавляемый автомобиль.</param>
        /// <exception cref="ArgumentNullException">Автомобиль не передан.</exception>
        /// <exception cref="DomainConflictException">В парке уже есть автомобиль с этим идентификатором или номером.</exception>
        public void Add(Car car)
        {
            ArgumentNullException.ThrowIfNull(car);
            lock (this.SyncRoot)
            {
                if (this.cars.Any(existing => existing.Id == car.Id || string.Equals(existing.Plate, car.Plate, StringComparison.Ordinal)))
                {
                    throw new DomainConflictException("Автомобиль с таким идентификатором или номером уже зарегистрирован.");
                }

                this.cars.Add(car);
            }
        }
    }
}
