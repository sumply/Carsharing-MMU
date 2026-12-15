// <copyright file="TariffTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;

    /// <summary>Проверки ставки и обязательных реквизитов тарифа.</summary>
    [TestFixture]
    public sealed class TariffTests
    {
        private static readonly Guid TariffId = new Guid("00000000-0000-0000-0000-000000000004");

        /// <summary>Ставки в целых копейках сохраняются без округления.</summary>
        /// <param name="rate">Допустимая ставка за минуту.</param>
        [TestCaseSource(nameof(ValidRates))]
        public void Constructor_WholeKopecks_PreservesRate(decimal rate)
        {
            var tariff = new Tariff(TariffId, "  Поминутный ", rate);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tariff.Id, Is.EqualTo(TariffId));
                Assert.That(tariff.Name, Is.EqualTo("Поминутный"));
                Assert.That(tariff.RatePerMinute, Is.EqualTo(rate));
            }
        }

        /// <summary>Недопустимая ставка отклоняется при создании.</summary>
        /// <param name="rate">Неположительная ставка или сумма с долей копейки.</param>
        [TestCaseSource(nameof(InvalidRates))]
        public void Constructor_InvalidRate_ThrowsArgumentOutOfRangeException(decimal rate)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => new Tariff(TariffId, "Поминутный", rate));
            Assert.That(error!.ParamName, Is.EqualTo("ratePerMinute"));
        }

        /// <summary>После отказа сохраняется действующая ставка.</summary>
        /// <param name="rate">Недопустимая новая ставка.</param>
        [TestCaseSource(nameof(InvalidRates))]
        public void ChangeRate_InvalidRate_PreservesPreviousRate(decimal rate)
        {
            var tariff = new Tariff(TariffId, "Поминутный", 10m);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => tariff.ChangeRate(rate));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error!.ParamName, Is.EqualTo("ratePerMinute"));
                Assert.That(tariff.RatePerMinute, Is.EqualTo(10m));
            }
        }

        /// <summary>Допустимая новая ставка применяется к тому же тарифу.</summary>
        [Test]
        public void ChangeRate_ValidRate_UpdatesCurrentRate()
        {
            var tariff = new Tariff(TariffId, "Поминутный", 10m);

            tariff.ChangeRate(15.25m);

            Assert.That(tariff.RatePerMinute, Is.EqualTo(15.25m));
        }

        /// <summary>У тарифа должен быть идентификатор.</summary>
        [Test]
        public void Constructor_EmptyId_ThrowsArgumentException()
        {
            var error = Assert.Throws<ArgumentException>(() => new Tariff(Guid.Empty, "Поминутный", 10m));
            Assert.That(error!.ParamName, Is.EqualTo("id"));
        }

        /// <summary>Название тарифа обязательно.</summary>
        [Test]
        public void Constructor_NullName_ThrowsArgumentNullException()
        {
            var error = Assert.Throws<ArgumentNullException>(() => new Tariff(TariffId, null!, 10m));
            Assert.That(error!.ParamName, Is.EqualTo("name"));
        }

        /// <summary>Пустое или пробельное название тарифа отклоняется.</summary>
        /// <param name="name">Недопустимое название.</param>
        [TestCase("")]
        [TestCase("  ")]
        public void Constructor_BlankName_ThrowsArgumentException(string name)
        {
            var error = Assert.Throws<ArgumentException>(() => new Tariff(TariffId, name, 10m));
            Assert.That(error!.ParamName, Is.EqualTo("name"));
        }

        private static IEnumerable<TestCaseData> ValidRates()
        {
            yield return new TestCaseData(0.01m).SetArgDisplayNames("one_kopeck");
            yield return new TestCaseData(10.00m).SetArgDisplayNames("ten_rubles");
            yield return new TestCaseData(10.000m).SetArgDisplayNames("trailing_zero");
        }

        private static IEnumerable<TestCaseData> InvalidRates()
        {
            yield return new TestCaseData(-1m).SetArgDisplayNames("negative");
            yield return new TestCaseData(0m).SetArgDisplayNames("zero");
            yield return new TestCaseData(1.001m).SetArgDisplayNames("fractional_kopeck");
        }
    }
}
