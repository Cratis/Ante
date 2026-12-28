// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { basePath, pathWithinLobby } from '../basePath';

const documentWith = (content: string | null) => ({
    querySelector: () => (content === null ? null : { getAttribute: () => content }),
}) as unknown as Pick<Document, 'querySelector'>;

describe('when reading the base path', () => {
    it('should read the path the server filled in', () => basePath(documentWith('/lobby')).should.equal('/lobby'));
    it('should be the root when the server filled in nothing', () => basePath(documentWith('')).should.equal(''));
    it('should be the root when there is no meta element', () => basePath(documentWith(null)).should.equal(''));
    it('should not take another host', () => basePath(documentWith('//evil.example.com')).should.equal(''));
    it('should drop a trailing slash', () => basePath(documentWith('/lobby/')).should.equal('/lobby'));
});

describe('when finding the path within the lobby', () => {
    it('should remove the base path', () => pathWithinLobby('/lobby/invite/abc', '/lobby').should.equal('/invite/abc'));
    it('should be the root at the base path itself', () => pathWithinLobby('/lobby', '/lobby').should.equal('/'));
    it('should keep a path that only starts with the same letters', () => pathWithinLobby('/lobbyist/register', '/lobby').should.equal('/lobbyist/register'));
    it('should keep the path at the root of the host', () => pathWithinLobby('/register', '').should.equal('/register'));
});
