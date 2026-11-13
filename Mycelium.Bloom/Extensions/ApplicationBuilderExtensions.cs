// ------------------------------------------------------------------------------------------------
// <copyright file="ApplicationBuilderExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;

    /// <summary>
    /// Provides the request pipeline steps of Mycelium Bloom.
    /// </summary>
    public static class ApplicationBuilderExtensions
    {
        /// <summary>
        /// Defines the request pipeline steps of the application.
        /// </summary>
        /// <param name="app">The application whose pipeline is configured.</param>
        extension(IApplicationBuilder app)
        {
            /// <summary>
            /// Moves a first path segment that carries a server address into the path base, so that every page, asset and
            /// circuit of <c>/{server}/account</c> is served as under <c>/account</c> and the pages read the server from the
            /// base address. Must run before an explicit <c>UseRouting</c>, as the routing that the web application adds on its
            /// own runs first and would match the path with the segment still in it.
            /// </summary>
            /// <returns>The supplied application builder.</returns>
            public IApplicationBuilder UseServerPathBase()
            {
                ArgumentNullException.ThrowIfNull(app);

                return app.Use((context, next) =>
                {
                    MoveServerSegment(context.Request);
                    return next(context);
                });
            }
        }

        /// <summary>
        /// Moves the first segment of the path of a request into its path base when it carries a server address.
        /// </summary>
        /// <param name="request">The request whose path is read.</param>
        private static void MoveServerSegment(HttpRequest request)
        {
            var path = request.Path.Value;

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var end = path.IndexOf('/', 1);
            var segment = end < 0 ? path[1..] : path[1..end];

            if (Uri.TryReadServerSegment(segment, out _))
            {
                request.PathBase = request.PathBase.Add(new PathString($"/{segment}"));
                request.Path = new PathString(end < 0 ? "/" : path[end..]);
            }
        }
    }
}
