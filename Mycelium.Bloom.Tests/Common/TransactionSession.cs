// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionSession.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Common
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;
    using Moq.Protected;

    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    internal static class TransactionSession
    {
        public static ServiceProvider CreateProvider(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
        {
            var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
            handler.Protected().Setup("Dispose", ItExpr.IsAny<bool>());
            handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .Returns(sendAsync);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["ServerConnection:RequestTimeout"] = "00:00:30" }).Build();
            var services = new ServiceCollection();
            services.AddSessionServices(configuration);
            services.AddHttpClient(nameof(Session)).ConfigurePrimaryHttpMessageHandler(() => handler.Object);
            services.AddApplicationServices();
            return services.BuildServiceProvider(validateScopes: true);
        }

        public static Mock<ISessionService> Create(Func<(Guid ProjectId, Guid BranchId)?> branch)
        {
            var context = new Mock<ISessionContext>(MockBehavior.Strict);
            context.SetupGet(x => x.Client).Returns(Mock.Of<IPsmApiClient>());
            context.SetupGet(x => x.CurrentBranch).Returns(branch);
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            session.Setup(x => x.ExecuteAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task>>(), CancellationToken.None))
                .Returns(async (Func<ISessionContext, CancellationToken, Task> operation, CancellationToken token) =>
                {
                    await operation(context.Object, token);
                    return Result.Success;
                });
            session.Setup(x => x.MutateAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>>>(), CancellationToken.None))
                .Returns((Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>> operation, CancellationToken token) => operation(context.Object, token));
            return session;
        }
    }
}
