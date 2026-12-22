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
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Moq;

    using Mycelium.SDK.REST;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    internal static class TransactionSession
    {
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
