// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Ante;

/// <summary>
/// Validates <see cref="AnteOptions.PathBase"/> at startup.
/// </summary>
public static partial class PathBaseValidator
{
    [GeneratedRegex("^(/[A-Za-z0-9_-][A-Za-z0-9._-]*)+$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 100)]
    private static partial Regex PlainPath { get; }

    /// <summary>
    /// Validates the path base: empty, or one or more path segments of letters, digits, <c language="text">-</c>,
    /// <c language="text">_</c> and <c language="text">.</c>, starting with <c language="text">/</c> and without a trailing <c language="text">/</c>.
    /// </summary>
    /// <param name="options">The options holding the path base.</param>
    /// <exception cref="AntePathBaseInvalid">The path base is not a plain path.</exception>
    public static void Validate(AnteOptions options)
    {
        if (string.IsNullOrEmpty(options.PathBase))
        {
            return;
        }

        if (!PlainPath.IsMatch(options.PathBase))
        {
            throw new AntePathBaseInvalid(options.PathBase);
        }
    }
}

/// <summary>
/// The exception thrown when <see cref="AnteOptions.PathBase"/> is not a plain path.
/// </summary>
/// <param name="pathBase">The configured value.</param>
public class AntePathBaseInvalid(string pathBase) : Exception(
    $"Ante:PathBase '{pathBase}' must be empty or a path such as /lobby: segments of letters, digits, '-', '_' and '.', starting with '/' and without a trailing '/'.");
