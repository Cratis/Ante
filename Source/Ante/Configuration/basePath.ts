// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * Reads the path the lobby is served under, such as `/lobby`, from the `base-path` meta element the server fills in.
 * @param source The document to read from.
 * @returns The path without a trailing slash, or an empty string at the root of the host.
 */
export const basePath = (source: Pick<Document, 'querySelector'> | undefined = globalThis.document): string => {
    const value = typeof source?.querySelector === 'function'
        ? source.querySelector('meta[name="base-path"]')?.getAttribute('content') ?? ''
        : '';
    return value.startsWith('/') && !value.startsWith('//') ? value.replace(/\/+$/, '') : '';
};

/**
 * Gets the path of the current page within the lobby, without the path the lobby is served under.
 * @param pathname The path of the page, such as `window.location.pathname`.
 * @param base The path the lobby is served under.
 * @returns The path within the lobby, always starting with `/`.
 */
export const pathWithinLobby = (pathname: string, base: string = basePath()): string => {
    if (base.length === 0 || (pathname !== base && !pathname.startsWith(`${base}/`))) {
        return pathname;
    }

    const within = pathname.slice(base.length);
    return within.length === 0 ? '/' : within;
};
