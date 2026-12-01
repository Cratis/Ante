// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, describe, it, vi } from 'vitest';
import { useHostRedirect } from '../useHostRedirect';

// The CI runner shares its module cache across files; reload the hook after installing this file's mocks.
vi.hoisted(() => { vi.resetModules(); });

// Drive the real hook's state/effects with a small synchronous dispatcher: the project's node test
// environment has no DOM renderer. Effects and their cleanup run on dependency changes as in React.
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
    HostUrl: { use: () => [{ isSuccess: true, data: { hostAppUrl: 'https://{tenant}.example.com/', signInPath: '/' } }] },
}));

const render = (statusOrganizationName: string) => {
    let result!: ReturnType<typeof useHostRedirect>;
    for (let pass = 0; pass < 15; pass++) {
        harness.begin();
        result = useHostRedirect({ gate: 'redirectAutomatically', statusOrganizationName, hostAppUnavailableMessage: 'Unavailable' });
        if (!harness.needsRender()) return result;
    }
    throw new Error('The hook did not settle');
};

const navigated = () => (globalThis as unknown as { window: { location: { href: string } } }).window.location.href;

describe('when the status query stops reporting the organization name', () => {
    afterEach(() => { harness.reset(); vi.unstubAllGlobals(); });

    const stubWindow = () => vi.stubGlobal('window', { location: { origin: 'https://ante.example.com', port: '', href: '' } });

    it('should reuse the last name the server reported', () => {
        stubWindow();
        render('Acme-Corp');
        // The destination is built through a URL, which lower-cases the hostname; the tenant name itself
        // keeps the casing it was derived with, and uniqueness ignores case either way.
        navigated().should.equal('https://acme-corp.example.com/');

        stubWindow();
        render('');
        navigated().should.equal('https://acme-corp.example.com/');
    });

    it('should not navigate at all when the server has never reported a name', () => {
        stubWindow();
        render('');
        navigated().should.equal('');
    });

    it('should offer no way for a caller to supply the redirect tenant itself', () => {
        stubWindow();
        // The tenant is derived server-side from the typed organization name, so the only name this hook
        // may build a hostname from is the one the status query reports.
        Object.keys(render('Acme-Corp')).should.eql(['errorMessages', 'navigateToHost']);
    });
});
