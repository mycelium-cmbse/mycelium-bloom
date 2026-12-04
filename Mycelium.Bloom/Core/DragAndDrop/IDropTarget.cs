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

    /// <summary>Provides the reactive acceptance capability observed by mounted drop presentation.</summary>
    /// <typeparam name="TPayload">The supported drag payload.</typeparam>
    public interface IDropTarget<in TPayload> : INotifyPropertyChanged where TPayload : DragPayload
    {
        /// <summary>Checks current target policy without mutating presentation or semantic state.</summary>
        /// <param name="payload">The typed payload to examine.</param>
        /// <returns>Whether the target currently permits this payload.</returns>
        bool CanAccept(TPayload payload);
    }

    /// <summary>Performs an authoritative application operation at a typed target location.</summary>
    /// <typeparam name="TPayload">The supported drag payload.</typeparam>
    /// <typeparam name="TLocation">The target-specific location.</typeparam>
    public interface IDropTarget<in TPayload, in TLocation> : IDropTarget<TPayload> where TPayload : DragPayload
    {
        /// <summary>Revalidates policy and performs the target's application operation.</summary>
        /// <param name="payload">The existing typed payload.</param>
        /// <param name="location">The resolved target location.</param>
        /// <returns>The acceptance status and exact operation result.</returns>
        DropResult Accept(TPayload payload, TLocation location);
    }
}
