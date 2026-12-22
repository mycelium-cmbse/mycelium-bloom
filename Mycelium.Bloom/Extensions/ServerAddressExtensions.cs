// ------------------------------------------------------------------------------------------------
// <copyright file="ServerAddressExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using System.Buffers.Text;
    using System.Text;

    /// <summary>
    /// Reads and writes the address of a model server, as the user types it and as the first segment of every route
    /// that works on that server, so that a refreshed or shared page opens the same server again.
    /// </summary>
    public static class ServerAddressExtensions
    {
        /// <summary>
        /// The base64url form of "http", which starts the segment of every http or https address, so that the first segment of
        /// any other route is refused without being decoded.
        /// </summary>
        private const string HttpPrefix = "aHR0";

        /// <summary>
        /// The longest segment that is decoded, the form of an address of about 1,500 characters, so that a longer first segment
        /// of a request is refused without being decoded.
        /// </summary>
        private const int MaxSegmentLength = 2048;

        /// <summary>
        /// Decodes a route segment strictly, so that a segment that is not UTF-8 text is refused instead of read.
        /// </summary>
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);

        /// <summary>
        /// Defines the route segment of a server address.
        /// </summary>
        /// <param name="address">The address of the server.</param>
        extension(Uri address)
        {
            /// <summary>
            /// Gets the address as one route segment: its absolute form in base64url, without padding.
            /// </summary>
            public string ServerSegment => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(address.AbsoluteUri));
        }

        /// <summary>
        /// Defines how a server address is read from the user's text or from a route segment.
        /// </summary>
        extension(Uri)
        {
            /// <summary>
            /// Reads a server address typed by the user: an absolute http or https address without a user name or a password.
            /// </summary>
            /// <param name="text">The typed text.</param>
            /// <param name="address">The address read, or <see langword="null" /> when the text is not one.</param>
            /// <returns>A value indicating whether the text is a server address.</returns>
            public static bool TryReadServerAddress(string text, out Uri address)
            {
                if (Uri.TryCreate(text?.Trim(), UriKind.Absolute, out address) && address.Scheme is "http" or "https" && address.UserInfo.Length == 0)
                {
                    return true;
                }

                address = null;
                return false;
            }

            /// <summary>
            /// Reads the server address that a route segment carries.
            /// </summary>
            /// <param name="segment">The route segment, as the <c>ServerSegment</c> of an address writes it.</param>
            /// <param name="address">The address read, or <see langword="null" /> when the segment does not carry one.</param>
            /// <returns>A value indicating whether the segment carries a server address.</returns>
            public static bool TryReadServerSegment(string segment, out Uri address)
            {
                address = null;

                if (segment?.StartsWith(HttpPrefix, StringComparison.Ordinal) != true || segment.Length > MaxSegmentLength || !Base64Url.IsValid(segment))
                {
                    return false;
                }

                try
                {
                    return Uri.TryReadServerAddress(StrictUtf8.GetString(Base64Url.DecodeFromChars(segment)), out address);
                }
                catch (DecoderFallbackException)
                {
                    return false;
                }
            }
        }
    }
}
