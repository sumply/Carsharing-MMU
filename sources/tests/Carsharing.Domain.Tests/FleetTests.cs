// <copyright file="FleetTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using NUnit.Framework;

    /// <summary>Проверки регистрации автомобилей в парке.</summary>
    [TestFixture]
    public sealed class FleetTests
    {
        private static readonly Guid FirstId = new Guid("00000000-0000-0000-0000-000000000001");
        private static readonly Guid SecondId = new Guid("00000000-0000-0000-0000-000000000002");

        /// <summary>Добавление машины сохраняет ранее полученный снимок.</summary>
        [Test]
        public void Cars_AfterAdd_PreservesSnapshot()
        {
            var fleet = new Fleet();
            var first = new Car(FirstId, "А123ВС77");
            var second = new Car(SecondId, "В456ЕК77");
            fleet.Add(first);
            var snapshot = fleet.Cars;

            fleet.Add(second);

            Assert.That(snapshot, Is.EqualTo(new[] { first }));
            Assert.That(fleet.Cars, Is.EquivalentTo(new[] { first, second }));
        }

        /// <summary>Отказ по номеру или ID оставляет в парке исходный экземпляр.</summary>
        /// <param name="id">Идентификатор второй машины.</param>
        /// <param name="plate">Номер второй машины.</param>
        [TestCase("00000000-0000-0000-0000-000000000002", "  а123вс77 ")]
        [TestCase("00000000-0000-0000-0000-000000000001", "В456ЕК77")]
        public void Add_ConflictingCar_PreservesOriginal(string id, string plate)
        {
            var fleet = new Fleet();
            var original = new Car(FirstId, "А123ВС77");
            fleet.Add(original);
            var conflicting = new Car(new Guid(id), plate);

            Assert.Throws<DomainConflictException>(() => fleet.Add(conflicting));

            Assert.That(fleet.Cars, Has.Count.EqualTo(1));
            Assert.That(fleet.Cars[0], Is.SameAs(original));
        }

        /// <summary>Отказ при отсутствии автомобиля сохраняет пустой парк.</summary>
        [Test]
        public void Add_NullCar_LeavesFleetEmpty()
        {
            var fleet = new Fleet();

            var error = Assert.Throws<ArgumentNullException>(() => fleet.Add(null!));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("car"));
                Assert.That(fleet.Cars, Is.Empty);
            }
        }
    }
}
