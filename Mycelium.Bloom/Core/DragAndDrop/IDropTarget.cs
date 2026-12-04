// ------------------------------------------------------------------------------------------------
// <copyright file="IDropTarget.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.DragAndDrop
{
    using System.ComponentModel;

    using Mycelium.Bloom.Model.DragAndDrop;

    /// <summary>Provides reactive acceptance and a compile-time typed application drop result.</summary>
    /// <typeparam name="TPayload">The supported drag payload.</typeparam>
    /// <typeparam name="TLocation">The target-specific location.</typeparam>
    /// <typeparam name="TResult">The exact application operation result.</typeparam>
    public interface IDropTarget<in TPayload, in TLocation, out TResult> : INotifyPropertyChanged
        where TPayload : DragPayload where TResult : DropResult
    {
        /// <summary>Checks current target policy without mutating presentation or semantic state.</summary>
        /// <param name="payload">The typed payload to examine.</param>
        /// <returns>Whether the target currently permits this payload.</returns>
        bool CanAccept(TPayload payload);
        /// <summary>Revalidates policy and performs the target's application operation.</summary>
        /// <param name="payload">The existing typed payload.</param>
        /// <param name="location">The resolved target location.</param>
        /// <returns>The acceptance status and exact operation result.</returns>
        TResult Accept(TPayload payload, TLocation location);
    }
}
