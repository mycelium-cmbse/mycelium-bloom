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
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.SDK.REST;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Dal;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    internal static class TransactionSession
    {
        public static IWorkspaceProjectViewModel ReadyWorkspace()
        {
            var workspace = new Mock<IWorkspaceProjectViewModel>(MockBehavior.Strict);
            workspace.Setup(model => model.IsCurrent(It.IsAny<ISessionContext>())).Returns(true);
            workspace.SetupGet(model => model.ModelRoots).Returns([]);
            return workspace.Object;
        }

        public static Mock<ISessionContext> ConfigureModel(Mock<ISessionService> session, IAssembler assembler)
        {
            var context = new Mock<ISessionContext>(MockBehavior.Strict);
            context.SetupGet(value => value.Client).Returns(Mock.Of<IPsmApiClient>());
            context.SetupGet(value => value.Assembler).Returns(assembler);
            context.Setup(value => value.LoadBranchHead(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Callback((Guid project, Guid branch, CancellationToken _) => context.SetupGet(value => value.CurrentBranch).Returns((project, branch)))
                .Returns(Task.CompletedTask);
            session.Setup(value => value.ExecuteAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
                .Returns(async (Func<ISessionContext, CancellationToken, Task> operation, CancellationToken token) =>
                {
                    await operation(context.Object, token);
                    return Result.Success;
                });
            session.Setup(value => value.MutateAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task<ErrorOr<IElement[]>>>>(), It.IsAny<CancellationToken>()))
                .Returns((Func<ISessionContext, CancellationToken, Task<ErrorOr<IElement[]>>> operation, CancellationToken token) => operation(context.Object, token));
            return context;
        }

        public static ServiceProvider CreateProvider(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync, IWorkspaceProjectViewModel workspace = null)
        {
            var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
            handler.Protected().Setup("Dispose", ItExpr.IsAny<bool>());
            handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .Returns(sendAsync);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["ServerConnection:RequestTimeout"] = "00:00:30" }).Build();
            var services = new ServiceCollection();
            services.AddSessionServices(configuration);
            services.AddOrganizationServices(configuration);
            if (workspace is not null)
            {
                services.AddScoped(_ => workspace);
            }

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
