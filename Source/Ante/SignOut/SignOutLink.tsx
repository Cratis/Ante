// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import strings from 'Strings';
import { basePath } from '../Configuration/basePath';
import './SignOutLink.css';

/**
 * The AuthProxy well-known path that ends the current session. It is a plain anonymous `GET` that,
 * for an OIDC session, also ends the identity provider's session before landing on `redirect`.
 */
const SIGN_OUT_PATH = '/.cratis/logout';

/**
 * The way off a page for someone who is signed in as the wrong account. Everything reachable from the
 * lobby sits behind the sign-in that produced the problem, so without this they are stuck with whichever
 * account the browser holds a session for. A plain link rather than a command: sign-out belongs to the
 * proxy, and a navigation works even when the rest of the page is in a failed state.
 * @returns The sign-out link.
 */
export const SignOutLink = () => (
    <p className='sign-out'>
        {strings.signOut.prompt}{' '}
        <a className='sign-out__link' href={`${SIGN_OUT_PATH}?redirect=${encodeURIComponent(`${basePath()}/`)}`}>{strings.signOut.label}</a>
    </p>
);
