// ------------------------------------------------------------------------------------------------
// <copyright file="ClipboardTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.Clipboard
{
    using System;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.JSInterop;

    using Mycelium.Bloom.Components.UI.Molecules.Clipboard;

    [TestFixture]
    public sealed class ClipboardTestFixture
    {
        private const string ModulePath = "./Components/UI/Molecules/Clipboard/Clipboard.razor.js";

        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase("orbital@example.org", true, null, true)]
        [TestCase("orbital@example.org", false, null, false)]
        [TestCase("orbital@example.org", true, typeof(JSException), false)]
        [TestCase("orbital@example.org", true, typeof(JSDisconnectedException), false)]
        [TestCase(" ", true, null, false)]
        public async Task VerifyACopyReportsWhetherTheBrowserAcceptedTheText(string text, bool accepted, Type failure, bool expected)
        {
            var copy = this.context.JSInterop.SetupModule(ModulePath).Setup<bool>("copyText", text);

            if (failure is null)
            {
                copy.SetResult(accepted);
            }
            else
            {
                copy.SetException((Exception)Activator.CreateInstance(failure, "Interop failed."));
            }

            var component = this.context.Render<Clipboard>();
            var copied = await component.InvokeAsync(() => component.Instance.CopyAsync(text));
            await component.Instance.DisposeAsync();

            Assert.That(copied, Is.EqualTo(expected));
        }
    }
}
