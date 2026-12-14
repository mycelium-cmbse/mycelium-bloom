// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionServiceHttpTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Transactions
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;
    using Moq.Protected;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    [TestFixture]
    public sealed class TransactionServiceHttpTestFixture
    {
        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncUsesTheSharedSdkConnectionAndInvalidatesAfterReconnect(bool rejected)
        {
            var project = Guid.NewGuid();
            var branch = Guid.NewGuid();
            var commit = Guid.NewGuid();
            var deleted = Guid.NewGuid();
            var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
            handler.Protected().Setup("Dispose", ItExpr.IsAny<bool>());
            handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.Is<HttpRequestMessage>(x => x.Method == HttpMethod.Get), ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", Encoding.UTF8, "application/json") });
            string body = null;
            Uri destination = null;
            handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.Is<HttpRequestMessage>(x => x.Method == HttpMethod.Post), ItExpr.IsAny<CancellationToken>())
                .Returns(async (HttpRequestMessage request, CancellationToken cancellationToken) =>
                {
                    destination = request.RequestUri;
                    body = await request.Content.ReadAsStringAsync(cancellationToken);
                    return new HttpResponseMessage(rejected ? HttpStatusCode.Conflict : HttpStatusCode.Created)
                    {
                        Content = new StringContent(rejected ? "{\"@type\":\"Error\",\"description\":\"The branch changed.\"}" : $"{{\"@type\":\"Commit\",\"@id\":\"{commit}\"}}", Encoding.UTF8, "application/json")
                    };
                });
            var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
            factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler.Object, disposeHandler: false));
            var services = new ServiceCollection();
            services.AddApplicationServices();
            services.AddSingleton(factory.Object);
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var scope = provider.CreateScope();
            var session = scope.ServiceProvider.GetRequiredService<ISessionService>();
            var workspace = scope.ServiceProvider.GetRequiredService<IWorkspaceContextService>();
            var service = scope.ServiceProvider.GetRequiredService<ITransactionService>();
            var server = new Uri("https://model.example/api");
            var opened = await session.OpenAsync(server);
            Assert.That(opened.IsError, Is.False);
            workspace.ActivateBranch(project, branch);
            var changes = new ChangeSet();
            changes.Delete(deleted);

            var result = await service.SubmitAsync(changes, "Delete element");

            Assert.That(result.IsError, Is.EqualTo(rejected));
            if (rejected)
            {
                Assert.That(result.FirstError.Description, Is.EqualTo("The branch changed."));
            }
            else
            {
                Assert.That(result.Value.Id, Is.EqualTo(commit));
            }
            using var json = JsonDocument.Parse(body);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(destination.AbsolutePath, Is.EqualTo($"/api/projects/{project}/commits"));
                Assert.That(destination.Query, Is.EqualTo($"?branchId={branch}"));
                Assert.That(json.RootElement.GetProperty("change").GetArrayLength(), Is.EqualTo(1));
                Assert.That(json.RootElement.GetProperty("change")[0].GetProperty("identity").GetProperty("@id").GetGuid(), Is.EqualTo(deleted));
                Assert.That(changes.Count, Is.EqualTo(1));
                Assert.That(service.IsCommitting, Is.False);
            }
            session.Close();
            Assert.That(workspace.ActiveBranch, Is.Null);

            opened = await session.OpenAsync(server);
            Assert.That(opened.IsError, Is.False);
            var stale = await service.SubmitAsync(changes, "Do not reuse old target");
            Assert.That(stale.IsError, Is.True);
            handler.Protected().Verify("SendAsync", Times.Once(), ItExpr.Is<HttpRequestMessage>(x => x.Method == HttpMethod.Post), ItExpr.IsAny<CancellationToken>());
            session.Close();
            handler.Object.Dispose();
        }
    }
}
