// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// @vitest-environment jsdom

import React, { act } from 'react';
import { createRoot, Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, it, vi } from 'vitest';
import sinon from 'sinon';
import { Guid } from '@cratis/fundamentals';
import { CommandStepper, StepperPanel } from '@cratis/components/CommandDialog';
import { AcceptInvitation } from '../../Invitations/UserSetup/UserSetup';
import { FieldError } from '../../Accessibility/FieldError';
import { LegalAcceptanceField } from '../LegalAcceptanceField';

Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });

const message = 'You must accept the terms and conditions and the privacy policy to proceed.';
const invitationId = Guid.parse('f61541c5-0ee8-429a-b29a-a37e8434d1b9');

const rejectedResult = {
    correlationId: Guid.empty.toString(),
    isSuccess: false,
    isAuthorized: true,
    isValid: false,
    hasExceptions: false,
    validationResults: [{ severity: 3, message, members: ['acceptedLegalTerms'], state: {} }],
    exceptionMessages: [],
    exceptionStackTrace: '',
    authorizationFailureReason: '',
    response: null
};

const flush = () => new Promise(resolve => setTimeout(resolve, 0));

// A stepper left at the default validateOn="blur" never republishes the client-side verdict on a
// checkbox's own onChange, so once a real failed submit put a server error on acceptedLegalTerms,
// checking the box - which never blurs it - could not clear it. Exercises the native CommandStepper +
// AcceptInvitation submit path, not setCustomFieldError, so the fix is proven against the actual failure
// mode rather than a shortcut around it.
describe('when the checkbox is checked after a rejected submission', () => {
    let root: Root;
    let container: HTMLDivElement;
    let checkbox: HTMLInputElement;
    let submitButton: HTMLButtonElement;
    let fetchStub: sinon.SinonStub;

    beforeEach(async () => {
        fetchStub = sinon.stub().resolves({ status: 200, json: async () => rejectedResult });
        vi.stubGlobal('fetch', fetchStub);

        container = document.createElement('div');
        document.body.append(container);
        root = createRoot(container);
        await act(async () => {
            root.render(React.createElement(CommandStepper<AcceptInvitation>, {
                command: AcceptInvitation,
                validateOnInit: true,
                validateOn: 'both',
                okLabel: 'Accept',
                errorDisplayComponent: FieldError,
                initialValues: {
                    invitationId,
                    firstName: 'Jane',
                    lastName: 'Doe',
                    acceptedLegalTerms: false,
                    acceptedLegalVersion: 'legal-v1'
                }
            },
                React.createElement(StepperPanel, { header: 'Terms' },
                    React.createElement(LegalAcceptanceField<AcceptInvitation>, { value: c => c.acceptedLegalTerms, onShowDocument: () => { } }))));
        });
        // validateOnInit's silent validation settles a tick after the render commits; let it land
        // before reading isCommandFormValid off it, or Submit would still read as disabled from its
        // unvalidated default and the click below would do nothing.
        await act(async () => { await flush(); });

        checkbox = container.querySelector('input[type="checkbox"]')!;
        submitButton = [...container.querySelectorAll('button')].find(button => button.textContent === 'Accept')!;
        await act(async () => {
            submitButton.click();
            await flush();
        });
    });

    afterEach(async () => {
        await act(async () => root.unmount());
        container.remove();
        vi.unstubAllGlobals();
    });

    it('should have submitted to the server rather than failing client-side validation', () => fetchStub.calledOnce.should.be.true);
    it('should mark the checkbox invalid after the rejected submit', () => checkbox.getAttribute('aria-invalid')!.should.equal('true'));
    it('should disable submit after the rejected submit', () => submitButton.disabled.should.be.true);

    describe('and the checkbox is then checked without blurring it', () => {
        beforeEach(async () => {
            await act(async () => {
                checkbox.click();
                await flush();
            });
        });

        it('should clear the invalid state', () => (checkbox.getAttribute('aria-invalid') === null).should.be.true);
        it('should re-enable submit', () => submitButton.disabled.should.be.false);
    });
});
