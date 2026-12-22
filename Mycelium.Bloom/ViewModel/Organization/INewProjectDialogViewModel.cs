// ------------------------------------------------------------------------------------------------
// <copyright file="INewProjectDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the dialog that creates a project: the values typed and the project created. An error whose field is
    /// <see cref="ErrorFields.Name" /> is the <see cref="NameError" /> and stays until the name changes; an error without a field
    /// is the <see cref="IFormDialogViewModel.DialogError" />.
    /// </summary>
    public interface INewProjectDialogViewModel : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the name of the organization that receives the project.
        /// </summary>
        string OrganizationName { get; }

        /// <summary>
        /// Gets or sets the name of the project.
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// Gets or sets the description of the project, possibly empty.
        /// </summary>
        string Description { get; set; }

        /// <summary>
        /// Gets or sets the mode of the project.
        /// </summary>
        ProjectMode Mode { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether branching is on for the project.
        /// </summary>
        bool IsBranchingEnabled { get; set; }

        /// <summary>
        /// Gets a value indicating whether branching was on in the organization defaults when the dialog opened.
        /// </summary>
        bool IsBranchingDefault { get; }

        /// <summary>
        /// Gets or sets the name of the default branch.
        /// </summary>
        string DefaultBranch { get; set; }

        /// <summary>
        /// Gets a value indicating whether the project can be created: a name and a default branch are typed and no creation runs.
        /// </summary>
        bool CanCreate { get; }

        /// <summary>
        /// Gets the refusal of the name, such as a name that another project of the organization has, or <see langword="null" />.
        /// </summary>
        Error? NameError { get; }

        /// <summary>
        /// Gets the stream of the projects created through the dialog.
        /// </summary>
        IObservable<FunctionalProject> Created { get; }

        /// <summary>
        /// Gets the command that creates the project and closes the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> CreateCommand { get; }

        /// <summary>
        /// Gets the command that resets the values and opens the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }
    }
}
