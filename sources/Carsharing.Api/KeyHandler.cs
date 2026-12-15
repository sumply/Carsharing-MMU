// <copyright file="KeyHandler.cs" company="Автор">
// Copyright (c) Автор 2026. Carsharing.
// </copyright>

namespace Carsharing.Api
{
    using System;
    using System.Security.Claims;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Threading.Tasks;
    using Carsharing.Api.Data;
    using Carsharing.Domain;
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;

    /// <summary>Идентификация клиента по хешу выданного ключа или администратора по конфигурации.</summary>
    internal sealed class KeyHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly CarsharingDb db;
        private readonly IConfiguration configuration;

        /// <summary>Инициализирует новый экземпляр класса <see cref="KeyHandler"/>.</summary>
        /// <param name="options">Настройки схемы.</param>
        /// <param name="logger">Фабрика журналов.</param>
        /// <param name="encoder">Кодирование адресов.</param>
        /// <param name="db">Контекст данных.</param>
        /// <param name="configuration">Конфигурация сервера.</param>
        public KeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, CarsharingDb db, IConfiguration configuration)
            : base(options, logger, encoder)
        {
            this.db = db;
            this.configuration = configuration;
        }

        /// <summary>Вычисляет отпечаток ключа клиента.</summary>
        /// <param name="key">Секрет клиента.</param>
        /// <returns>Хеш SHA256.</returns>
        internal static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

        /// <inheritdoc/>
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var key = this.Request.Headers["X-Api-Key"].ToString();
            if (string.IsNullOrWhiteSpace(key))
            {
                return AuthenticateResult.NoResult();
            }

            var admin = this.configuration["AdminKey"];
            if (!string.IsNullOrWhiteSpace(admin) && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(admin)))
            {
                return this.Authenticate("Admin", "admin");
            }

            var hash = Hash(key);
            var customer = await this.db.Set<Customer>().SingleOrDefaultAsync(c => EF.Property<string>(c, "KeyHash") == hash, this.Context.RequestAborted).ConfigureAwait(false);
            return customer == null
                ? AuthenticateResult.Fail("Неизвестный ключ.")
                : this.Authenticate("Customer", customer.Id.ToString());
        }

        private AuthenticateResult Authenticate(string role, string name)
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.Role, role)], this.Scheme.Name);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), this.Scheme.Name));
        }
    }
}
