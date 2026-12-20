// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Ante;

/// <summary>
/// Validates <see cref="AnteOptions.PathBase"/> at startup.
/// </summary>
public static partial class PathBaseValidator
{
    [GeneratedRegex(@"^(/[A-Za-z0-9_-][A-Za-z0-9._-]*)+\z", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 100)]
    private static partial Regex PlainPath { get; }

    /// <summary>
    /// Validates the path base: empty, or one or more path segments of letters, digits, <c language="text">-</c>,
    /// <c language="text">_</c> and <c language="text">.</c>, starting with <c language="text">/</c> and without a trailing <c language="text">/</c>.
    /// </summary>
    /// <param name="options">The options holding the path base.</param>
    /// <exception cref="AntePathBaseInvalid">The path base is not a plain path or overlaps a root-owned route.</exception>
    public static void Validate(AnteOptions options)
    {
        var pathBase = options.PathBase ??= string.Empty;
        if (pathBase.Length == 0)
        {
            return;
        }

        if (!PlainPath.IsMatch(pathBase))
        {
            throw new AntePathBaseInvalid(pathBase);
        }

        var mount = new PathString(pathBase);
        foreach (var prefix in RootRoutes.ReservedPrefixes)
        {
            var rootRoute = new PathString(prefix);
            if (mount.StartsWithSegments(rootRoute, StringComparison.OrdinalIgnoreCase) ||
                rootRoute.StartsWithSegments(mount, StringComparison.OrdinalIgnoreCase))
            {
                throw new AntePathBaseInvalid(pathBase, prefix);
            }
        }
    }
}

/// <summary>
/// The exception thrown when <see cref="AnteOptions.PathBase"/> is not a usable mount path.
/// </summary>
public class AntePathBaseInvalid : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AntePathBaseInvalid"/> class for a path that is not plain.
    /// </summary>
    /// <param name="pathBase">The configured value.</param>
    public AntePathBaseInvalid(string pathBase)
        : base($"Ante:PathBase '{pathBase}' must be empty or a path such as /lobby: segments of letters, digits, '-', '_' and '.', starting with '/' and without a trailing '/'.")
    {
    }

    internal AntePathBaseInvalid(string pathBase, string reservedPrefix)
        : base($"Ante:PathBase '{pathBase}' overlaps the root route '{reservedPrefix}'. Choose a different mount path.")
    {
    }
}
