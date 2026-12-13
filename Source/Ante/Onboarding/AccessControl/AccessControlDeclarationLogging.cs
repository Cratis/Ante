// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Ante.Onboarding.AccessControl;

internal static partial class AccessControlDeclarationLogging
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Recorded the access-control declaration from store '{SourceStore}' for environment '{Environment}' with {RoleCount} roles")]
    internal static partial void LogDeclarationRecorded(this ILogger<AccessControlDeclarationReceiver> logger, string sourceStore, string environment, int roleCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Access-control declaration inbox registration failed; retrying in the background")]
    internal static partial void LogDeclarationRegistrationFailed(this ILogger<AccessControlDeclarationRegistration> logger, Exception exception);
}
