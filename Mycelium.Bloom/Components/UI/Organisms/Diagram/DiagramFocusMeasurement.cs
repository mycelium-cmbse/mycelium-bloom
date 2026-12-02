// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramFocusMeasurement.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.Diagram
{
    /// <summary>Transfers one mount-owned focus measurement in browser client pixels.</summary>
    /// <param name="Version">The browser measurement identity used to reject stale results.</param>
    /// <param name="TargetLeft">The focused element's client left.</param>
    /// <param name="TargetTop">The focused element's client top.</param>
    /// <param name="TargetWidth">The focused element's client width.</param>
    /// <param name="TargetHeight">The focused element's client height.</param>
    /// <param name="CanvasLeft">The owning canvas's client left.</param>
    /// <param name="CanvasTop">The owning canvas's client top.</param>
    /// <param name="CanvasWidth">The owning canvas's client width.</param>
    /// <param name="CanvasHeight">The owning canvas's client height.</param>
    /// <param name="CanvasLayoutWidth">The canvas width before ancestor transforms.</param>
    /// <param name="CanvasLayoutHeight">The canvas height before ancestor transforms.</param>
    public sealed record DiagramFocusMeasurement(long Version, double TargetLeft, double TargetTop, double TargetWidth, double TargetHeight,
        double CanvasLeft, double CanvasTop, double CanvasWidth, double CanvasHeight, double CanvasLayoutWidth, double CanvasLayoutHeight);
}
