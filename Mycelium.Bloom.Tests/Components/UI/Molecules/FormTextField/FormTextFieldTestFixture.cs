// ------------------------------------------------------------------------------------------------
// <copyright file="FormTextFieldTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.FormTextField
{
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using ErrorOr;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Components.UI.Molecules.FormTextField;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Tests.Common;

    [TestFixture]
    public sealed class FormTextFieldTestFixture
    {
        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyTheHelpTextDescribesTheInputAndAReadOnlyInputCannotBeTypedIn(bool readOnly)
        {
            var component = this.context.Render<FormTextField>(parameters => parameters
                .Add(field => field.Id, "email")
                .Add(field => field.Label, "Email address")
                .Add(field => field.HelpText, readOnly ? "It cannot be changed." : string.Empty)
                .Add(field => field.ReadOnly, readOnly));
            var input = component.Find("input");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(input.HasAttribute("readonly"), Is.EqualTo(readOnly));
                Assert.That(input.GetAttribute("aria-describedby"), Is.EqualTo(readOnly ? "email-help" : null));
                Assert.That(component.FindAll("#email-help"), Has.Count.EqualTo(readOnly ? 1 : 0));
            }
        }

        [TestCase(0, false, "input")]
        [TestCase(3, true, "textarea")]
        public async Task VerifyTheFieldReportsItsValueAndShowsTheErrorThatNamesIt(int rows, bool hasError, string element)
        {
            var value = string.Empty;

            var component = this.context.Render<FormTextField>(parameters => parameters
                .Add(field => field.Id, "name")
                .Add(field => field.Label, "Name")
                .Add(field => field.Rows, rows)
                .Add(field => field.Error, hasError ? Error.Conflict(ErrorCodes.Conflict, "Taken.") : null)
                .Add(field => field.ValueChanged, EventCallback.Factory.Create<string>(this, changed => value = changed)));

            await component.InvokeAsync(() => rows > 0 ? component.FindComponent<BbTextarea>().Instance.JsOnInput("Aurora") : component.FindComponent<BbInputGroupInput>().Instance.JsOnInput("Aurora"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(value, Is.EqualTo("Aurora"));
                Assert.That(component.Find(element).GetAttribute("aria-invalid"), Is.EqualTo(hasError ? "true" : "false"));
                Assert.That(component.FindAll("#name-error"), Has.Count.EqualTo(hasError ? 1 : 0));
            }
        }
    }
}
