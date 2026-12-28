// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, describe, it, vi } from 'vitest';
import { applySelectedLocale, LOCALE_COOKIE_NAME } from '../applyInitialLocale';

describe('when setting the locale cookie', () => {
    afterEach(() => vi.unstubAllGlobals());

    it.each([
        ['', '/'],
        ['/onboarding/lobby', '/onboarding/lobby'],
    ])('should scope the cookie to the lobby at %j', (mount, path) => {
        const documentStub = {
            querySelector: () => ({ getAttribute: () => mount }),
            documentElement: { setAttribute: vi.fn() },
            cookie: '',
        };
        vi.stubGlobal('document', documentStub);
        vi.stubGlobal('window', { location: { protocol: 'https:' } });

        applySelectedLocale('en');

        const cookie = documentStub.cookie.split('; ');
        cookie.should.include(`${LOCALE_COOKIE_NAME}=en`);
        cookie.should.include(`Path=${path}`);
    });
});
