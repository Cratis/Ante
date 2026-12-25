---
title: A host on another Chronicle kernel
description: How a host or operator that runs on a different Chronicle kernel than Ante feeds Ante's host stores and receives its replies over a federation link, with the policy entries each direction needs.
---

Ante reads a host's requests from `Ante:HostStores` and answers on its own outbox. When the host, or the operator that invites on a product's behalf, runs on a different kernel, the same events cross a Chronicle federation link in both directions. Ante's configuration does not change; the link makes the host's outbox appear as a source on Ante's kernel, and Ante's outbox appear as a source on the host's.

This needs Chronicle 19.276.0 or later: named tags (the `audience` and `from` addresses), audience-limited grants, and opt-in personal data cross a link from that version.

## Requests: host to Ante

On Ante's kernel, bind the host's outbox as a consumer binding whose `LogicalSource` is the name used in `Ante:HostStores`, and whose target store and namespace are Ante's own:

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
| Host to Ante | `UserInvitedToJoinTenant`, `UserInvitedToCreateTenant`, `InvitationRevoked`, `InvitationReissueRequested`, `OrganizationNameReserved`, `OrganizationNameReleased`, `LegalDocumentSetPublished`, `LegalDocumentSetActivated` | `Audiences`: the lobby's audience (`Ante:Audience`) |

An invitation names a person, so the request types that carry an address or a name must be listed in `ProtectedEventTypes` for the personal data to cross. The host's kernel releases the values, and Ante's kernel protects them again under the same subject, so erasing the subject on either side still reaches the copy.

## Replies: Ante to the host

Bind Ante's outbox on the host's (or operator's) kernel the same way, with a logical source the host reads, and grant:

| Direction | Event types | Limited to |
|-----------|-------------|-----------|
| Ante to host | `InvitationTokenIssued`, `InvitationRejected`, `InvitationToJoinTenantAccepted`, `InvitationToCreateTenantAccepted`, `OrganizationRegistrationCompleted`, `LegalTermsAccepted`, the legal activation acknowledgement | `Audiences`: the requester's audience (the `from` it sent) |

Ante addresses every reply to the `from` of the request it answers, so a grant limited to one requester's audience carries that requester's replies and none of another's. When several products share a namespace on Ante's kernel, give each product its own entry with its own audience.

## What `from` and `Ante:OperatorAudience` mean over a link

`from` is a named tag, so it crosses the link with the event and Ante reads it from the request exactly as on one kernel. A reply is addressed to it, and the link's audience limit decides which requester's kernel receives it.

`Ante:OperatorAudience` is the address for a reply to something no request caused, such as a self-service sign-up. It is the audience the operator's side of the link is limited to, so a sign-up is reported to the operator over the same link and to nobody else.

## Check it

Invite a person from the host, then check, in this order: the request is in Ante's inbox with its `audience` tag; `InvitationTokenIssued` is on Ante's outbox addressed to the host's `from`; and the token reaches the host's own store. A second requester on the same Ante must receive none of these. The link's status in the Workbench shows each direction's cursor and any event it left behind.
