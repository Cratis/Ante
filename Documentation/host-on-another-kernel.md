---
title: A host on another Chronicle kernel
description: How a host or operator that runs on a different Chronicle kernel than Ante feeds Ante's host stores and receives its replies over a federation link, with the policy entries each direction needs.
---

Ante reads a host's requests from `Ante:HostStores` and answers on its own outbox. When the host, or the operator that invites on a product's behalf, runs on a different kernel, the same events cross a Chronicle federation link in both directions. Ante's configuration does not change; the link makes the host's outbox appear as a source on Ante's kernel, and Ante's outbox appear as a source on the host's.

This needs Chronicle 19.276.0 or later: named tags (the `audience` and `from` addresses), audience-limited grants, and opt-in personal data cross a link from that version.

## Requests: host to Ante

On Ante's kernel, bind the host's outbox as a consumer binding whose `LogicalSource` is the name used in `Ante:HostStores`, and whose target store and namespace are Ante's own.

The settings below go under `Cratis:Chronicle:Federation`. Each direction is its own link, so both kernels need `Enabled`, a listener certificate (`CertificatePath`) and a federation port the other kernel can reach (35100 by default). `ClientCertificate` names an entry under `Certificates`.

```json
"Bindings": {
  "operator": {
    "LogicalSource": "operator",
    "Endpoint": "https://operator.example.com:35100",
    "ServerPin": "sha256:...",
    "ClientCertificate": "ante",
    "RemoteEventStore": "operator",
    "RemoteNamespace": "Default",
    "TargetEventStore": "Ante",
    "TargetNamespace": "Default"
  }
}
```

The namespace must be the one Ante runs in, because Ante selects one fixed namespace per instance. On the host's kernel, grant the link only what Ante reads and only for Ante's audience:

| Direction | Event types | Limited to |
|-----------|-------------|-----------|
| Host to Ante | `UserInvitedToJoinTenant`, `UserInvitedToCreateTenant`, `InvitationRevoked`, `InvitationReissueRequested`, `InvitationErasureRequested`, `OrganizationNameReserved`, `OrganizationNameReleased`, `OnboardingProvisioningCompleted` | `Audiences`: the lobby's audience (`Ante:Audience`) |

Add these event types when Ante is configured to read them:

| Ante's configuration | Event types |
|----------------------|-------------|
| `Ante:Legal:Source=Inbox`, with this host as `Ante:Legal:PublisherStore` | `LegalDocumentSetPublished` |
| `Ante:Registration:Review=true` | `OrganizationRegistrationApproved`, `OrganizationRegistrationDeclineRequested` |
| `Ante:HostOutcomes:Mode=DurableRequired` | `HostProvisioningAttemptStarted`, `HostProvisioningSucceeded`, `HostProvisioningFailed`, `HostProvisioningRequiresNewInvitation` |

An event type with personal data crosses only when the grant also lists it in `ProtectedEventTypes`. For requests these are `UserInvitedToJoinTenant`, `UserInvitedToCreateTenant` and, with registration review, `OrganizationRegistrationDeclineRequested`. The link skips an event whose type is not listed and continues with the next one.

The host's kernel releases the personal data, and Ante's kernel protects it again with its own key for the same subject. Keys never cross the link, so erasing a subject on one kernel does not erase the copy on the other. To erase an invitation in Ante, publish `InvitationErasureRequested` and wait for `InvitationErasureAcknowledged`.

## Replies: Ante to the host

Bind Ante's outbox on the host's (or operator's) kernel the same way, with a logical source the host reads, and grant:

| Direction | Event types | Limited to |
|-----------|-------------|-----------|
| Ante to host | `InvitationTokenIssued`, `InvitationRejected`, `InvitationToJoinTenantAccepted`, `InvitationToCreateTenantAccepted`, `InvitationErasureAcknowledged`, `OrganizationRegistrationCompleted`, `LegalTermsAccepted`, `LegalDocumentSetActivated`, `OnboardingProvisioningConfirmed` | `Audiences`: the requester's audience (the `from` it sent) |

With `Ante:Registration:Review=true`, also grant `OrganizationRegistrationAwaitingReview` and `OrganizationRegistrationDeclined`.

These replies carry personal data and cross only when they are listed in `ProtectedEventTypes`: `InvitationTokenIssued`, `InvitationToJoinTenantAccepted`, `InvitationToCreateTenantAccepted`, `OrganizationRegistrationCompleted`, `OrganizationRegistrationAwaitingReview` and `OrganizationRegistrationDeclined`. `InvitationTokenIssued` also contains the invitation token, so decide deliberately whether it may leave Ante's kernel. Without it, the host does not receive the token it needs to send the invitation link.

Ante addresses every reply to the `from` of the request it answers, so a grant limited to one requester's audience carries that requester's replies and none of another's. When several products share a namespace on Ante's kernel, give each product its own client certificate and its own grant with its own audience.

## What `from` and `Ante:OperatorAudience` mean over a link

`from` is a named tag, so it crosses the link with the event and Ante reads it from the request exactly as on one kernel. A reply is addressed to it, and the link's audience limit decides which requester's kernel receives it.

`Ante:OperatorAudience` is the address for a reply to something no request caused, such as a self-service sign-up. It is the audience the operator's side of the link is limited to, so a sign-up is reported to the operator over the same link and to nobody else.

## Check it

Invite a person from the host, then check, in this order: the request is in Ante's inbox with its `audience` tag; `InvitationTokenIssued` is on Ante's outbox addressed to the host's `from`; and the token reaches the host's own store. A second requester on the same Ante must receive none of these. The link's status in the Workbench shows each direction's cursor and any event it left behind.
