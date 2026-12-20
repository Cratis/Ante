// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { OrganizationSetupPage } from '../Invitations/OrganizationSetup/OrganizationSetupPage';
import { UserSetupPage } from '../Invitations/UserSetup/UserSetupPage';
import { RegistrationPage } from '../Organization/Registration/RegistrationPage';
import { useContext, useEffect, useRef } from 'react';
import { Arc, ArcContext } from '@cratis/arc.react';
import { useIdentity } from '@cratis/arc.react/identity';
import { InvitationIdentityDetails } from '../Invitations/Accepting/Accepting';
import { InvitationFlowType } from '../Contracts/Invitations/InvitationFlowType';
import { getFlowTypeFromInvitationToken, getInvitationToken, normalizeFlowType } from '../Invitations/Accepting/invitationToken';
import '@cratis/components/styles';
import { localeHttpHeaders } from '../Locale/localeHttpHeaders';
import { useLocale } from '../Locale/LocaleContext';
import { basePath, pathWithinLobby } from '../Configuration/basePath';

function InvitationRouter() {
    const identity = useIdentity(InvitationIdentityDetails);

    const details = identity.isSet ? (identity.details as unknown as InvitationIdentityDetails) : null;
    const invitationToken = getInvitationToken();
    const flowType = normalizeFlowType(details?.flowType)
        ?? getFlowTypeFromInvitationToken(invitationToken)
        ?? InvitationFlowType.joinTenant;

    return flowType === InvitationFlowType.createTenant
        ? <OrganizationSetupPage invitationToken={invitationToken} />
        : <UserSetupPage invitationToken={invitationToken} />;
}

function LocaleTransportReconnect() {
    const locale = useLocale();
    const { reconnectQueries } = useContext(ArcContext);
    const previousLocale = useRef(locale);
    useEffect(() => {
        if (previousLocale.current !== locale) {
            previousLocale.current = locale;
            reconnectQueries?.();
        }
    }, [locale, reconnectQueries]);
    return null;
}

function App() {
    const pathname = pathWithinLobby(window.location.pathname);
    const isRegistrationPath = pathname === '/register' || pathname.startsWith('/register/');
    return (
        <Arc queryDirectMode={true} httpHeadersCallback={localeHttpHeaders} apiBasePath={basePath()}>
            <LocaleTransportReconnect />
            {isRegistrationPath ? <RegistrationPage /> : <InvitationRouter />}
        </Arc>
    );
}

export default App;
