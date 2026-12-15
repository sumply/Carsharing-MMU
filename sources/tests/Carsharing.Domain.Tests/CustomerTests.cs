// <copyright file="CustomerTests.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Domain.Tests
{
    using System;
    using NUnit.Framework;

    /// <summary>Проверки регистрации клиента.</summary>
    [TestFixture]
    public sealed class CustomerTests
    {
        private static readonly Guid CustomerId = new Guid("00000000-0000-0000-0000-000000000003");

        /// <summary>У клиента сохраняются идентификатор и отображаемое имя.</summary>
        [Test]
        public void Constructor_ValidCustomer_PreservesIdentityAndName()
        {
            var customer = new Customer(CustomerId, "  Ирина Петрова ");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(customer.Id, Is.EqualTo(CustomerId));
                Assert.That(customer.Name, Is.EqualTo("Ирина Петрова"));
            }
        }

        /// <summary>Имя обязательно.</summary>
        [Test]
        public void Constructor_NullName_ThrowsArgumentNullException()
        {
            var error = Assert.Throws<ArgumentNullException>(() => new Customer(CustomerId, null!));
            Assert.That(error!.ParamName, Is.EqualTo("name"));
        }

        /// <summary>Пустые и пробельные имена отклоняются.</summary>
        /// <param name="name">Недопустимое имя.</param>
        [TestCase("")]
        [TestCase("  ")]
        public void Constructor_BlankName_ThrowsArgumentException(string name)
        {
            var error = Assert.Throws<ArgumentException>(() => new Customer(CustomerId, name));
            Assert.That(error!.ParamName, Is.EqualTo("name"));
        }

        /// <summary>У клиента должен быть идентификатор.</summary>
        [Test]
        public void Constructor_EmptyId_ThrowsArgumentException()
        {
            var error = Assert.Throws<ArgumentException>(() => new Customer(Guid.Empty, "Ирина"));
            Assert.That(error!.ParamName, Is.EqualTo("id"));
        }
    }
}
