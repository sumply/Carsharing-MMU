// <copyright file="CarTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;

    /// <summary>Проверки автомобиля, его идентичности и обслуживания.</summary>
    [TestFixture]
    public sealed class CarTests
    {
        private static readonly Guid CarId = new Guid("00000000-0000-0000-0000-000000000001");
        private static readonly Guid OtherId = new Guid("00000000-0000-0000-0000-000000000002");

        /// <summary>Новая машина доступна и хранит нормализованный номер.</summary>
        [Test]
        public void Constructor_ValidPlate_CreatesAvailableCar()
        {
            var car = new Car(CarId, "  а123вс77 ");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(car.Id, Is.EqualTo(CarId));
                Assert.That(car.Plate, Is.EqualTo("А123ВС77"));
                Assert.That(car.Status, Is.EqualTo(CarStatus.Available));
            }
        }

        /// <summary>Номер обязателен.</summary>
        [Test]
        public void Constructor_NullPlate_ThrowsArgumentNullException()
        {
            var error = Assert.Throws<ArgumentNullException>(() => new Car(CarId, null!));
            Assert.That(error!.ParamName, Is.EqualTo("plate"));
        }

        /// <summary>Пустые и пробельные номера отклоняются.</summary>
        /// <param name="plate">Недопустимый номер.</param>
        [TestCase("")]
        [TestCase("  ", TestName = "Constructor_WhitespacePlate_ThrowsArgumentException")]
        public void Constructor_BlankPlate_ThrowsArgumentException(string plate)
        {
            var error = Assert.Throws<ArgumentException>(() => new Car(CarId, plate));
            Assert.That(error!.ParamName, Is.EqualTo("plate"));
        }

        /// <summary>Пустой идентификатор отклоняется.</summary>
        [Test]
        public void Constructor_EmptyId_ThrowsArgumentException()
        {
            var error = Assert.Throws<ArgumentException>(() => new Car(Guid.Empty, "А123ВС77"));
            Assert.That(error!.ParamName, Is.EqualTo("id"));
        }

        /// <summary>При одном типе и ID другие поля не определяют равенство.</summary>
        [Test]
        public void Equals_SameTypeAndId_HasEqualHash()
        {
            var original = new Car(CarId, "А123ВС77");
            var copy = new Car(CarId, "В456ЕК77");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(original, Is.EqualTo(copy));
                Assert.That(original.GetHashCode(), Is.EqualTo(copy.GetHashCode()));
            }
        }

        /// <summary>Совпадения номера или идентификатора другого типа недостаточно.</summary>
        [Test]
        public void Equals_DifferentIdOrType_IsUnequal()
        {
            var car = new Car(CarId, "А123ВС77");
            var otherCar = new Car(OtherId, car.Plate);
            Entity customer = new Customer(CarId, "Ирина");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(car, Is.Not.EqualTo(otherCar));
                Assert.That(car, Is.Not.EqualTo(customer));
            }
        }

        /// <summary>Обслуживание сохраняет поиск по исходному идентификатору.</summary>
        [Test]
        public void SendToMaintenance_AvailableCar_RemainsInHashSet()
        {
            var car = new Car(CarId, "А123ВС77");
            var index = new HashSet<Car> { car };
            var originalHash = car.GetHashCode();

            car.SendToMaintenance();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(car.Status, Is.EqualTo(CarStatus.Maintenance));
                Assert.That(car.Id, Is.EqualTo(CarId));
                Assert.That(car.GetHashCode(), Is.EqualTo(originalHash));
                Assert.That(index.Contains(new Car(CarId, "В456ЕК77")), Is.True);
            }
        }

        /// <summary>Возврат с обслуживания восстанавливает доступность.</summary>
        [Test]
        public void ReturnFromMaintenance_ServicedCar_BecomesAvailable()
        {
            var car = new Car(CarId, "А123ВС77");
            car.SendToMaintenance();

            car.ReturnFromMaintenance();

            Assert.That(car.Status, Is.EqualTo(CarStatus.Available));
        }

        /// <summary>Повторная отправка в обслуживание сохраняет состояние.</summary>
        [Test]
        public void SendToMaintenance_ServicedCar_RejectsTransition()
        {
            var car = new Car(CarId, "А123ВС77");
            car.SendToMaintenance();

            Assert.Throws<DomainConflictException>(car.SendToMaintenance);
            Assert.That(car.Status, Is.EqualTo(CarStatus.Maintenance));
        }

        /// <summary>Возврат уже доступной машины отклоняется.</summary>
        [Test]
        public void ReturnFromMaintenance_AvailableCar_RejectsTransition()
        {
            var car = new Car(CarId, "А123ВС77");

            Assert.Throws<DomainConflictException>(car.ReturnFromMaintenance);
            Assert.That(car.Status, Is.EqualTo(CarStatus.Available));
        }
    }
}
