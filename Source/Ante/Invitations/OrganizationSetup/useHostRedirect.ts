// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useCallback, useEffect, useRef, useState } from 'react';
import { HostUrl } from '../../Configuration/Configuration';
import { resolveHostAppRedirectUrl } from '../../Configuration/hostAppRedirect';
import type { HostOutcomeGateDecision } from '../HostOutcomeGate';

export type HostRedirectOptions = {
    /** What the host-outcome gate currently permits. */
    gate: HostOutcomeGateDecision;
    /** The organization name the durable status already reports; empty until the host knows it. */
    statusOrganizationName: string;
    /** Message shown when setup published but the host destination could not be resolved. */
    hostAppUnavailableMessage: string;
};

/**
 * Sends the person to the host application once onboarding published and the gate permits handoff.
 * @param options The gate, the known organization name and the destination-failure message.
 * @returns The destination failures and the navigation action.
 */
export const useHostRedirect = ({ gate, statusOrganizationName, hostAppUnavailableMessage }: HostRedirectOptions) => {
    const [hostUrlResult] = HostUrl.use();
    const [errorMessages, setErrorMessages] = useState<string[]>([]);

    // The last organization name the server reported. The status query can momentarily answer without one -
    // a refreshed subscription, a status result arriving before the name is projected - and the redirect
    // would then have nowhere to go even though setup has published. Remembering the server's own last
    // answer keeps the destination resolvable without introducing a second source for it: the name the
    // person typed is a display name, and the tenant the host provisions is derived from it server-side,
    // so the client must never build the hostname out of what was typed into the field.
    const lastReportedNameRef = useRef('');

    useEffect(() => {
        if (statusOrganizationName) lastReportedNameRef.current = statusOrganizationName;
    }, [statusOrganizationName]);

    const navigateToHost = useCallback(() => {
        if (gate !== 'redirectAutomatically') return;
        if (!hostUrlResult.isSuccess) {
            setErrorMessages([hostAppUnavailableMessage]);
            return;
        }

        const organizationName = statusOrganizationName || lastReportedNameRef.current;
        if (!organizationName) return;

        const go = (config: { hostAppUrl: string, signInPath: string }) => {
            try {
                window.location.href = resolveHostAppRedirectUrl(config.hostAppUrl, organizationName, config.signInPath);
            } catch {
                // A malformed host configuration must present as a recoverable destination failure, not a
                // crashed page - setup already published, so the person's information was not lost.
                setErrorMessages([hostAppUnavailableMessage]);
            }
        };

        const config = hostUrlResult.data;
        if (!config.signInPath?.includes('expected_account=')) {
            go(config);
            return;
        }

        // The path names the expected account in an envelope that lives only minutes, and setup can take longer
        // than that. Ask for a fresh one right before leaving; the host refuses an expired envelope.
        new HostUrl().perform()
            .then(fresh => go(fresh.isSuccess ? fresh.data : config))
            .catch(() => go(config));
    }, [gate, hostUrlResult, statusOrganizationName, hostAppUnavailableMessage]);

    useEffect(() => {
        // Unchanged automatic redirect when the host-outcome screen was never opted into or configured -
        // 'showHostOutcome' instead lets the completion screen's own Continue action call navigateToHost,
        // and 'keepWaiting' means onboarding has not published yet, so there is nowhere to go.
        if (gate !== 'redirectAutomatically') return;
        navigateToHost();
    }, [gate, navigateToHost]);

    return {
        errorMessages,
        navigateToHost
    };
};
