// ------------------------------------------------------------------------------------------------
// <copyright file="McpAppViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.ViewModel.Hypha;

    [TestFixture]
    public sealed class McpAppViewModelTestFixture
    {
        private static readonly HyphaApp App = new("app-1", "ui://fabric/review-batch.html", default, default);

        private Mock<IFabricAppClient> client;

        private Mock<IHyphaPanelViewModel> conversation;

        private Mock<ILogger<McpAppViewModel>> logger;

        private McpAppViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.client = new Mock<IFabricAppClient>(MockBehavior.Strict);
            this.conversation = new Mock<IHyphaPanelViewModel>(MockBehavior.Strict);
            this.logger = new Mock<ILogger<McpAppViewModel>>();
            this.viewModel = new McpAppViewModel(App, this.client.Object, this.conversation.Object, this.logger.Object);
        }

        [Test]
        public void VerifyTheConstructorRejectsNullArguments()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new McpAppViewModel(null, this.client.Object, this.conversation.Object, this.logger.Object), Throws.ArgumentNullException);
                Assert.That(() => new McpAppViewModel(App, null, this.conversation.Object, this.logger.Object), Throws.ArgumentNullException);
                Assert.That(() => new McpAppViewModel(App, this.client.Object, null, this.logger.Object), Throws.ArgumentNullException);
                Assert.That(() => new McpAppViewModel(App, this.client.Object, this.conversation.Object, null), Throws.ArgumentNullException);
                Assert.That(this.viewModel.App, Is.SameAs(App));
            }
        }

        [Test]
        public async Task VerifyThePageOfTheAppIsReadFromFabric()
        {
            this.client.Setup(fabric => fabric.ReadAppAsync(App.ResourceUri, It.IsAny<CancellationToken>())).ReturnsAsync("<!doctype html>");

            var page = await this.viewModel.ReadAppAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(page, Is.EqualTo("<!doctype html>"));
                Assert.That(this.viewModel.Problem, Is.Null);
            }
        }

        [Test]
        public async Task VerifyAnAppThatCannotBeReadGivesTheReasonToTheView()
        {
            var changes = new List<string>();
            this.viewModel.PropertyChanged += (_, arguments) => changes.Add(arguments.PropertyName);
            this.client.Setup(fabric => fabric.ReadAppAsync(App.ResourceUri, It.IsAny<CancellationToken>())).ReturnsAsync(Error.Unexpected(description: "Bloom cannot reach Fabric."));

            var page = await this.viewModel.ReadAppAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(page, Is.Null);
                Assert.That(this.viewModel.Problem, Is.EqualTo("Bloom cannot reach Fabric."));
                Assert.That(changes, Is.EqualTo(new[] { nameof(IMcpAppViewModel.Problem) }));
            }
        }

        [Test]
        public void VerifyAnAppThatLeftThePageDuringTheReadShowsNoProblem()
        {
            using var cancellation = new CancellationTokenSource();
            this.client.Setup(fabric => fabric.ReadAppAsync(App.ResourceUri, cancellation.Token))
                .Callback(cancellation.Cancel)
                .ReturnsAsync(Error.Unexpected(description: "Bloom cannot reach Fabric."));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => this.viewModel.ReadAppAsync(cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.viewModel.Problem, Is.Null);
            }
        }

        [Test]
        public async Task VerifyAToolCallGivesTheResultOfFabric()
        {
            var arguments = new Dictionary<string, JsonElement> { ["decision"] = JsonSerializer.SerializeToElement("apply") };
            var answer = JsonSerializer.SerializeToElement(new { content = "Applied." });
            this.client.Setup(fabric => fabric.CallToolAsync("decide_batch", arguments, It.IsAny<CancellationToken>())).ReturnsAsync(answer);

            var result = await this.viewModel.CallToolAsync("decide_batch", arguments, CancellationToken.None);

            Assert.That(result.GetProperty("content").GetString(), Is.EqualTo("Applied."));
        }

        [Test]
        public async Task VerifyAToolCallThatFabricCannotAnswerGivesAFailedResultToTheApp()
        {
            this.client.Setup(fabric => fabric.CallToolAsync("plan_batch", It.IsAny<IDictionary<string, JsonElement>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.Forbidden(description: "An app may not call the tool 'plan_batch'."));

            var result = await this.viewModel.CallToolAsync("plan_batch", new Dictionary<string, JsonElement>(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.GetProperty("isError").GetBoolean(), Is.True);
                Assert.That(result.GetProperty("content")[0].GetProperty("text").GetString(), Is.EqualTo("An app may not call the tool 'plan_batch'."));
                Assert.That(this.viewModel.Problem, Is.Null, "The app explains a failed call itself.");
            }
        }

        [Test]
        public void VerifyTheTextOfTheAppGoesToTheConversation()
        {
            this.conversation.Setup(panel => panel.SetAppContext(App, "The user applied the batch."));

            this.viewModel.UpdateContext("The user applied the batch.");

            this.conversation.Verify(panel => panel.SetAppContext(App, "The user applied the batch."), Times.Once);
        }

        [Test]
        public void VerifyAMessageOfTheAppGoesToHyphaWithoutWaitingForTheAnswer()
        {
            var answer = new TaskCompletionSource();
            this.conversation.Setup(panel => panel.SendAppMessageAsync("Fix the mass of the camera.")).Returns(answer.Task);

            this.viewModel.SendMessage("Fix the mass of the camera.");

            this.conversation.Verify(panel => panel.SendAppMessageAsync("Fix the mass of the camera."), Times.Once);
            answer.SetResult();
        }

        [Test]
        public void VerifyAMessageThatHyphaCannotAnswerIsLogged()
        {
            var failure = new InvalidOperationException("The answer failed.");
            this.conversation.Setup(panel => panel.SendAppMessageAsync("Fix the mass of the camera.")).Returns(Task.FromException(failure));

            this.viewModel.SendMessage("Fix the mass of the camera.");

            this.logger.Verify(log => log.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), failure, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
        }

        [Test]
        public void VerifyAMessageWhoseAnswerIsStoppedIsNotLogged()
        {
            this.conversation.Setup(panel => panel.SendAppMessageAsync("Fix the mass of the camera.")).Returns(Task.FromCanceled(new CancellationToken(canceled: true)));

            this.viewModel.SendMessage("Fix the mass of the camera.");

            this.logger.VerifyNoOtherCalls();
        }

        [Test]
        public void VerifyAnAppThatTheBrowserCannotShowIsLoggedAndExplained()
        {
            var failure = new InvalidOperationException("No such module");

            this.viewModel.ReportDisplayFailure(failure);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Problem, Is.EqualTo(McpAppViewModel.DisplayFailureMessage));
                this.logger.Verify(log => log.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), failure, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            }
        }
    }
}
