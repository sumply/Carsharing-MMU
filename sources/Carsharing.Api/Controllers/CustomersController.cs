// <copyright file="CustomersController.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api.Controllers
{
    using System;
    using Carsharing.Api.Contracts;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    /// <summary>Регистрация клиентов.</summary>
    [ApiController]
    [Route("api/customers")]
    public sealed class CustomersController : ControllerBase
    {
        private readonly CarsharingDb db;

        /// <summary>Инициализирует новый экземпляр класса <see cref="CustomersController"/>.</summary>
        /// <param name="db">Контекст данных.</param>
        public CustomersController(CarsharingDb db)
        {
            this.db = db;
        }

        /// <summary>Зарегистрировать клиента и один раз выдать ключ.</summary>
        /// <param name="request">Данные запроса.</param>
        /// <returns>Ответ сервера.</returns>
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ProducesResponseType<CustomerResponse>(201)]
        [ProducesResponseType<ProblemDetails>(400)]
        public ActionResult<CustomerResponse> Register(CustomerRequest request)
        {
            var customer = new Customer(Guid.NewGuid(), request.Name);
            var key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            this.db.Add(customer).Property("KeyHash").CurrentValue = KeyHandler.Hash(key);
            this.Response.Headers.CacheControl = "no-store";
            return this.StatusCode(201, new CustomerResponse(customer.Id, customer.Name, key));
        }
    }
}
