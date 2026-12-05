// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, describe, it, vi } from 'vitest';
import { useHostRedirect } from '../useHostRedirect';

// The CI runner shares its module cache across files; reload the hook after installing this file's mocks.
vi.hoisted(() => { vi.resetModules(); });

// The same synchronous hook dispatcher as when_the_status_name_disappears: the node test environment has no DOM renderer.
const harness = vi.hoisted(() => {
    const slots: unknown[] = [];
    const cleanups: Array<(() => void) | undefined> = [];
    let index = 0;
    let dirty = false;
    const reset = () => { cleanups.forEach(cleanup => cleanup?.()); slots.length = 0; cleanups.length = 0; index = 0; dirty = false; };
    const begin = () => { index = 0; dirty = false; };
    const needsRender = () => dirty;
    const next = () => index++;
    const changed = (before: unknown[], after: unknown[]) => before.length !== after.length || before.some((value, i) => !Object.is(value, after[i]));
    return { slots, cleanups, next, begin, needsRender, changed, reset, markDirty: () => { dirty = true; } };
});

const fresh = vi.hoisted(() => ({ result: { isSuccess: true, data: { hostAppUrl: 'https://{tenant}.example.com/', signInPath: '/.cratis/login/google?expected_account=fresh' } } }));

vi.mock('react', async importOriginal => ({
    ...await importOriginal<typeof import('react')>(),
    useRef: (initial: unknown) => {
        const i = harness.next();
        return (harness.slots[i] ??= { current: initial });
    },
    useState: (initial: unknown) => {
        const i = harness.next();
        if (!(i in harness.slots)) harness.slots[i] = initial;
        return [harness.slots[i], (value: unknown) => { harness.slots[i] = value; harness.markDirty(); }];
    },
    useCallback: (callback: unknown) => callback,
    useEffect: (effect: () => void | (() => void), dependencies?: unknown[]) => {
        const i = harness.next();
        const previous = harness.slots[i] as unknown[] | undefined;
        if (!previous || !dependencies || harness.changed(previous, dependencies)) {
            harness.cleanups[i]?.();
            harness.slots[i] = dependencies;
            harness.cleanups[i] = effect() || undefined;
        }
    },
}));

vi.mock('../../../Configuration/Configuration', () => ({
    HostUrl: class {
        static use() {
            return [{ isSuccess: true, data: { hostAppUrl: 'https://{tenant}.example.com/', signInPath: '/.cratis/login/google?expected_account=stale' } }];
        }

        perform() {
            return Promise.resolve(fresh.result);
        }
    },
}));

const navigated = () => (globalThis as unknown as { window: { location: { href: string } } }).window.location.href;

describe('when the hand-off path names the expected account', () => {
    afterEach(() => { harness.reset(); vi.unstubAllGlobals(); });

    it('should leave with a freshly issued envelope, not the one fetched when the page opened', async () => {
        vi.stubGlobal('window', { location: { origin: 'https://ante.example.com', port: '', href: '' } });
        harness.begin();
        useHostRedirect({ gate: 'redirectAutomatically', statusOrganizationName: 'acme', hostAppUnavailableMessage: 'Unavailable' });
        await vi.waitFor(() => navigated().should.not.equal(''));
        navigated().should.equal('https://acme.example.com/.cratis/login/google?expected_account=fresh');
    });
});
