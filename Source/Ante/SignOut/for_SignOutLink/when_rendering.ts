// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { JSDOM } from 'jsdom';
import { afterEach, describe, it, vi } from 'vitest';
import { SignOutLink } from '../SignOutLink';

describe('when rendering the sign out link', () => {
    afterEach(() => vi.unstubAllGlobals());

    it.each([
        ['', '/'],
        ['/onboarding/lobby', '/onboarding/lobby/'],
    ])('should sign out at the proxy and return to the lobby at %j', (mount, destination) => {
        vi.stubGlobal('document', { querySelector: () => ({ getAttribute: () => mount }) });
        const markup = renderToStaticMarkup(createElement(SignOutLink));
        const page = new JSDOM(markup, { url: 'https://app.example.com' });
        const link = new URL(page.window.document.querySelector('a')!.href);

        link.origin.should.equal('https://app.example.com');
        link.pathname.should.equal('/.cratis/logout');
        link.searchParams.get('redirect')!.should.equal(destination);
    });
});
