// ------------------------------------------------------------------------------------------------
// <copyright file="DialogViewBase.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Common
{
    using System.ComponentModel;

    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Provides what every dialog view of a page receives besides its ViewModel: the element that takes the focus back.
    /// </summary>
    /// <typeparam name="TViewModel">The type of the ViewModel of the dialog.</typeparam>
    public abstract class DialogViewBase<TViewModel> : BloomReactiveComponentBase<TViewModel>
        where TViewModel : class, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets or sets the element that takes the focus back when the dialog closes, since the row or the menu entry that opened
        /// it may be gone.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }
    }
}
