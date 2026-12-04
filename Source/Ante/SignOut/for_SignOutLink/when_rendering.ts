// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import strings from 'Strings';
import { SignOutLink, SIGN_OUT_PATH } from '../SignOutLink';

describe('when rendering the sign out link', () => {
    const markup = renderToStaticMarkup(createElement(SignOutLink));

    it('should link to the proxy logout endpoint', () => markup.should.contain(`href="${SIGN_OUT_PATH}"`));
    it('should return to the site root afterwards', () => SIGN_OUT_PATH.should.equal('/.cratis/logout?redirect=%2F'));
    it('should show the translated label', () => markup.should.contain(strings.signOut.label));
    it('should show the translated prompt', () => markup.should.contain(strings.signOut.prompt));
});
